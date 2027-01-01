using System.Globalization;
using AutoCADCommandModel;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace AutoCADCommandDispatcher
{
    /// <summary>A layout or model space with the block table record that holds its entities.</summary>
    internal sealed class SpaceInfo
    {
        public SpaceInfo(Layout layout)
        {
            Layout = layout;
            Name = layout.LayoutName;
            BlockId = layout.BlockTableRecordId;
            TabOrder = layout.TabOrder;
            IsModel = layout.ModelType;
        }

        public Layout Layout { get; }
        public string Name { get; }
        public ObjectId BlockId { get; }
        public int TabOrder { get; }
        public bool IsModel { get; }
    }

    /// <summary>Read helpers shared by the drawing read commands. Every call runs inside the executor's transaction.</summary>
    internal static class DrawingQuery
    {
        public static List<SpaceInfo> AllSpaces(Database database)
        {
            var transaction = DrawingEdit.Top(database);
            var dictionary = (DBDictionary)transaction.GetObject(database.LayoutDictionaryId, OpenMode.ForRead);
            var spaces = new List<SpaceInfo>();
            foreach (DBDictionaryEntry entry in dictionary)
            {
                if (transaction.GetObject(entry.Value, OpenMode.ForRead, false) is Layout layout && !layout.IsErased)
                {
                    spaces.Add(new SpaceInfo(layout));
                }
            }

            return spaces
                .OrderBy(space => space.IsModel ? 0 : 1)
                .ThenBy(space => space.TabOrder)
                .ToList();
        }

        /// <summary>Null selects the current space, "*" every space, otherwise a layout name ignoring case.</summary>
        public static List<SpaceInfo> ResolveSpaces(Database database, string selector)
        {
            var spaces = AllSpaces(database);
            if (selector == null)
            {
                var current = spaces.FirstOrDefault(space => space.BlockId == database.CurrentSpaceId);
                if (current == null)
                {
                    throw new AutoCadCommandException("The current space is not a layout.");
                }

                return new List<SpaceInfo> { current };
            }

            if (LayoutSelector.IsAll(selector))
            {
                return spaces;
            }

            var named = spaces.FirstOrDefault(space => string.Equals(space.Name, selector, StringComparison.OrdinalIgnoreCase));
            if (named == null)
            {
                throw new InvalidParamsException($"Layout '{selector}' was not found.");
            }

            return new List<SpaceInfo> { named };
        }

        public static IEnumerable<Entity> Entities(BlockTableRecord record, Transaction transaction)
        {
            foreach (ObjectId id in record)
            {
                if (!id.IsValid || id.IsErased)
                {
                    continue;
                }

                if (transaction.GetObject(id, OpenMode.ForRead, false) is Entity entity && !entity.IsErased)
                {
                    yield return entity;
                }
            }
        }

        public static string DxfName(DBObject obj)
        {
            return (obj.GetRXClass()?.DxfName ?? obj.GetType().Name).ToUpperInvariant();
        }

        public static string HandleOf(DBObject obj)
        {
            return obj.Handle.ToString().ToUpperInvariant();
        }

        public static double Round(double value)
        {
            return Math.Round(value, 6);
        }

        public static object Point(Point3d point)
        {
            return new { x = Round(point.X), y = Round(point.Y), z = Round(point.Z) };
        }

        public static object Point(Point2d point)
        {
            return new { x = Round(point.X), y = Round(point.Y) };
        }

        public static object Vector(Vector3d vector)
        {
            return new { x = Round(vector.X), y = Round(vector.Y), z = Round(vector.Z) };
        }

        public static Extents3d? TryExtents(Entity entity)
        {
            try
            {
                return entity.GeometricExtents;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Empty text, rays and xlines have no extents.
                return null;
            }
        }

        public static object Bounds(Extents3d? extents)
        {
            return extents.HasValue
                ? new { min = Point(extents.Value.MinPoint), max = Point(extents.Value.MaxPoint) }
                : null;
        }

        public static Bounds2d ToBounds2d(Extents3d extents)
        {
            return new Bounds2d(extents.MinPoint.X, extents.MinPoint.Y, extents.MaxPoint.X, extents.MaxPoint.Y);
        }

        /// <summary>The text a reader sees for a text-like entity, or null when the entity carries no text of its own.</summary>
        public static string TextOf(Entity entity)
        {
            switch (entity)
            {
                case AttributeReference attribute:
                    return AttributeText(attribute);
                case DBText text:
                    return text.TextString;
                case MText mtext:
                    return mtext.Text;
                case Dimension dimension:
                    return DimensionText(dimension);
                case MLeader leader:
                    return LeaderText(leader);
                default:
                    return null;
            }
        }

        public static string AttributeText(AttributeReference attribute)
        {
            if (attribute.IsMTextAttribute)
            {
                using (var mtext = attribute.MTextAttribute)
                {
                    return mtext?.Text ?? attribute.TextString;
                }
            }

            return attribute.TextString;
        }

        public static string DimensionText(Dimension dimension)
        {
            try
            {
                return dimension.FormatMeasurement(dimension.Measurement, dimension.DimensionText ?? "");
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return Round(dimension.Measurement).ToString(CultureInfo.InvariantCulture);
            }
        }

        public static string LeaderText(MLeader leader)
        {
            if (leader.ContentType != ContentType.MTextContent)
            {
                return null;
            }

            using (var mtext = leader.MText)
            {
                return mtext?.Text;
            }
        }

        public static IEnumerable<AttributeReference> Attributes(BlockReference reference, Transaction transaction)
        {
            foreach (ObjectId id in reference.AttributeCollection)
            {
                if (!id.IsValid || id.IsErased)
                {
                    continue;
                }

                if (transaction.GetObject(id, OpenMode.ForRead, false) is AttributeReference attribute && !attribute.IsErased)
                {
                    yield return attribute;
                }
            }
        }

        /// <summary>Name of the block definition; for a dynamic block, the name of its base definition.</summary>
        public static string EffectiveName(BlockReference reference, Transaction transaction)
        {
            var id = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;
            return ((BlockTableRecord)transaction.GetObject(id, OpenMode.ForRead)).Name;
        }

        public static object Owner(Entity entity, Transaction transaction)
        {
            if (!(transaction.GetObject(entity.BlockId, OpenMode.ForRead, false) is BlockTableRecord owner))
            {
                return null;
            }

            if (owner.IsLayout && transaction.GetObject(owner.LayoutId, OpenMode.ForRead, false) is Layout layout)
            {
                return new { kind = "layout", name = layout.LayoutName };
            }

            return new { kind = "block", name = owner.Name };
        }

        public static object DescribeViewport(Viewport viewport)
        {
            var paperToModel = PaperToModel(viewport);
            object modelBounds = null;
            if (paperToModel.HasValue)
            {
                var halfWidth = viewport.Width / 2;
                var halfHeight = viewport.Height / 2;
                var center = viewport.CenterPoint;
                var corners = new[]
                {
                    new Point3d(center.X - halfWidth, center.Y - halfHeight, 0),
                    new Point3d(center.X - halfWidth, center.Y + halfHeight, 0),
                    new Point3d(center.X + halfWidth, center.Y + halfHeight, 0),
                    new Point3d(center.X + halfWidth, center.Y - halfHeight, 0)
                }.Select(corner => corner.TransformBy(paperToModel.Value)).ToArray();
                modelBounds = new
                {
                    min = Point(new Point3d(corners.Min(p => p.X), corners.Min(p => p.Y), corners.Min(p => p.Z))),
                    max = Point(new Point3d(corners.Max(p => p.X), corners.Max(p => p.Y), corners.Max(p => p.Z)))
                };
            }

            return new
            {
                handle = HandleOf(viewport),
                number = viewport.Number,
                isOn = viewport.On,
                isLocked = viewport.Locked,
                center = Point(viewport.CenterPoint),
                width = Round(viewport.Width),
                height = Round(viewport.Height),
                viewCenter = Point(viewport.ViewCenter),
                viewTarget = Point(viewport.ViewTarget),
                viewDirection = Vector(viewport.ViewDirection),
                twistAngle = Round(viewport.TwistAngle),
                customScale = viewport.CustomScale,
                isPlanView = viewport.ViewDirection.IsParallelTo(Vector3d.ZAxis),
                paperToModel = paperToModel.HasValue ? Rows(paperToModel.Value) : null,
                modelToPaper = paperToModel.HasValue ? Rows(paperToModel.Value.Inverse()) : null,
                modelBounds
            };
        }

        /// <summary>
        /// Paper space point to model space point. PSDCS to DCS undoes the viewport scale around its
        /// center and moves the center onto the view center; DCS to WCS applies the view plane,
        /// target and twist.
        /// </summary>
        public static Matrix3d? PaperToModel(Viewport viewport)
        {
            if (!(viewport.CustomScale > 0) || viewport.ViewDirection.IsZeroLength())
            {
                return null;
            }

            var center = viewport.CenterPoint;
            var viewCenter = new Point3d(viewport.ViewCenter.X, viewport.ViewCenter.Y, 0);
            var paperToDisplay = Matrix3d.Displacement(viewCenter - center)
                * Matrix3d.Scaling(1 / viewport.CustomScale, center);
            var displayToWorld = Matrix3d.Rotation(-viewport.TwistAngle, viewport.ViewDirection, viewport.ViewTarget)
                * Matrix3d.Displacement(viewport.ViewTarget - Point3d.Origin)
                * Matrix3d.PlaneToWorld(viewport.ViewDirection);
            return displayToWorld * paperToDisplay;
        }

        public static double[][] Rows(Matrix3d matrix)
        {
            var rows = new double[4][];
            for (var row = 0; row < 4; row++)
            {
                rows[row] = new double[4];
                for (var column = 0; column < 4; column++)
                {
                    // Not rounded: a 1:3 scale rounded to 6 digits drifts by centimetres at 1e5 mm.
                    rows[row][column] = matrix[row, column];
                }
            }

            return rows;
        }

        public static string Truncate(string text, int maxLength)
        {
            if (text == null || text.Length <= maxLength)
            {
                return text;
            }

            return text.Substring(0, maxLength) + "…";
        }
    }
}
