using System.Collections.Generic;
using AutoCADCommandModel;
using AutoCADCommandDispatcher.UI;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace AutoCADCommandDispatcher.Commands
{
    public sealed class ReplaceEntityCommand : IAutoCadCommand
    {
        public string Method => "autocad.replaceEntity";
        public bool RequiresDocument => true;
        public bool MutatesDocument => true;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = ReplaceEntityParameters.Parse(parameters);
            var outcome = Run(context.Database, parsed.SourceHandle, parsed.ReplacementHandle);
            if (outcome.Cancelled)
            {
                return new { cancelled = true, replaced = 0 };
            }

            return new
            {
                cancelled = false,
                scope = outcome.Scope,
                anchor = outcome.Anchor,
                replaced = outcome.Replaced,
                handles = outcome.Handles
            };
        }

        public static ReplaceEntityOutcome Run(Database database, string sourceHandle, string replacementHandle)
        {
            var source = DrawingEdit.OpenEntity(database, sourceHandle, OpenMode.ForRead);
            var replacement = DrawingEdit.OpenEntity(database, replacementHandle, OpenMode.ForRead);
            if (source.OwnerId != database.CurrentSpaceId)
            {
                throw new InvalidParamsException($"Object '{sourceHandle}' is not in the current space.");
            }

            RequireExtents(source, sourceHandle);
            RequireExtents(replacement, replacementHandle);

            var window = new ReplaceObjectsWindow();
            var accepted = AcadApp.ShowModalWindow(window);
            if (accepted != true)
            {
                return ReplaceEntityOutcome.Cancel();
            }

            var targets = CollectTargets(database, source, replacement, window.Scope);
            foreach (var target in targets)
            {
                var handle = target.Handle.ToString().ToUpperInvariant();
                RequireExtents(target, handle);
                RequireUnlocked(target, database);
            }

            var transaction = DrawingEdit.Top(database);
            var space = OpenCurrentSpaceForWrite(database);
            var handles = new List<string>(targets.Count);
            foreach (var target in targets)
            {
                var clone = CloneReplacement(database, space, replacement, transaction);
                var shift = Displacement(target, clone, window.Anchor);
                clone.TransformBy(Matrix3d.Displacement(shift));
                if (!target.IsWriteEnabled)
                {
                    target.UpgradeOpen();
                }

                target.Erase();
                handles.Add(clone.Handle.ToString().ToUpperInvariant());
            }

            return new ReplaceEntityOutcome(
                false,
                window.Scope == ReplaceScope.All ? "all" : "one",
                AnchorName(window.Anchor),
                handles);
        }

        private static List<Entity> CollectTargets(
            Database database,
            Entity source,
            Entity replacement,
            ReplaceScope scope)
        {
            if (scope == ReplaceScope.One)
            {
                return new List<Entity> { source };
            }

            var transaction = DrawingEdit.Top(database);
            var space = (BlockTableRecord)transaction.GetObject(database.CurrentSpaceId, OpenMode.ForRead);
            var kind = KindOf(source, transaction);
            var layer = source.Layer;
            var targets = new List<Entity>();
            foreach (ObjectId id in space)
            {
                if (!id.IsValid || id.IsErased || id == replacement.ObjectId)
                {
                    continue;
                }

                if (!(transaction.GetObject(id, OpenMode.ForRead, false) is Entity entity) || entity.IsErased)
                {
                    continue;
                }

                if (entity.Layer == layer && KindOf(entity, transaction) == kind)
                {
                    targets.Add(entity);
                }
            }

            return targets;
        }

        private static Entity CloneReplacement(
            Database database,
            BlockTableRecord space,
            Entity replacement,
            Transaction transaction)
        {
            var ids = new ObjectIdCollection { replacement.ObjectId };
            var mapping = new IdMapping();
            database.DeepCloneObjects(ids, space.ObjectId, mapping, false);
            var pair = mapping[replacement.ObjectId];
            if (!pair.IsCloned || pair.Value.IsNull)
            {
                throw new AutoCadCommandException("AutoCAD did not clone the replacement entity.");
            }

            return (Entity)transaction.GetObject(pair.Value, OpenMode.ForWrite);
        }

        private static BlockTableRecord OpenCurrentSpaceForWrite(Database database)
        {
            var space = (BlockTableRecord)DrawingEdit.Top(database).GetObject(database.CurrentSpaceId, OpenMode.ForWrite);
            if (!space.IsWriteEnabled)
            {
                space.UpgradeOpen();
            }

            return space;
        }

        private static Vector3d Displacement(Entity target, Entity clone, ReplaceAnchor anchor)
        {
            var from = AnchorOf(clone, anchor);
            var to = AnchorOf(target, anchor);
            return new Vector3d(to.X - from.X, to.Y - from.Y, to.Z - from.Z);
        }

        private static Xyz AnchorOf(Entity entity, ReplaceAnchor anchor)
        {
            var extents = entity.GeometricExtents;
            return ReplaceAnchorPoint.At(
                new Xyz(extents.MinPoint.X, extents.MinPoint.Y, extents.MinPoint.Z),
                new Xyz(extents.MaxPoint.X, extents.MaxPoint.Y, extents.MaxPoint.Z),
                anchor);
        }

        private static void RequireExtents(Entity entity, string handle)
        {
            try
            {
                if (entity.Bounds == null)
                {
                    throw new InvalidParamsException($"Object '{handle}' has no extents.");
                }

                _ = entity.GeometricExtents;
            }
            catch (InvalidParamsException)
            {
                throw;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                throw new InvalidParamsException($"Object '{handle}' has no extents.");
            }
        }

        private static void RequireUnlocked(Entity entity, Database database)
        {
            var transaction = DrawingEdit.Top(database);
            var layers = (LayerTable)transaction.GetObject(database.LayerTableId, OpenMode.ForRead);
            if (!layers.Has(entity.Layer))
            {
                throw new InvalidParamsException($"Layer '{entity.Layer}' was not found.");
            }

            var layer = (LayerTableRecord)transaction.GetObject(layers[entity.Layer], OpenMode.ForRead);
            if (layer.IsLocked)
            {
                throw new InvalidParamsException($"Layer '{layer.Name}' is locked.");
            }
        }

        /// <summary>
        /// What makes two entities "the same type" for the All scope. Every block reference
        /// has the DXF name INSERT, so a reference also carries its block name: replacing all
        /// "Door" references must leave "Window" references on the same layer alone.
        /// </summary>
        private static string KindOf(Entity entity, Transaction transaction)
        {
            var dxfName = entity.GetRXClass()?.DxfName ?? entity.GetType().Name;
            if (!(entity is BlockReference reference))
            {
                return dxfName;
            }

            // A dynamic block reference points at an anonymous *U definition whenever its
            // parameters differ from the defaults. DynamicBlockTableRecord is the named
            // definition behind it, and for an ordinary block it is the block itself.
            var definition = (BlockTableRecord)transaction.GetObject(reference.DynamicBlockTableRecord, OpenMode.ForRead);
            return dxfName + "|" + definition.Name.ToUpperInvariant();
        }

        private static string AnchorName(ReplaceAnchor anchor)
        {
            switch (anchor)
            {
                case ReplaceAnchor.LowerLeft:
                    return "lowerLeft";
                case ReplaceAnchor.LowerRight:
                    return "lowerRight";
                case ReplaceAnchor.UpperLeft:
                    return "upperLeft";
                case ReplaceAnchor.UpperRight:
                    return "upperRight";
                case ReplaceAnchor.Center:
                    return "center";
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(anchor));
            }
        }
    }

    public sealed class ReplaceEntityOutcome
    {
        public ReplaceEntityOutcome(bool cancelled, string scope, string anchor, IReadOnlyList<string> handles)
        {
            Cancelled = cancelled;
            Scope = scope;
            Anchor = anchor;
            Handles = handles ?? new string[0];
        }

        public static ReplaceEntityOutcome Cancel()
        {
            return new ReplaceEntityOutcome(true, null, null, new string[0]);
        }

        public bool Cancelled { get; }
        public string Scope { get; }
        public string Anchor { get; }
        public IReadOnlyList<string> Handles { get; }
        public int Replaced => Handles.Count;
    }
}
