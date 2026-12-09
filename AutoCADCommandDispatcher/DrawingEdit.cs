using AutoCADCommandModel;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace AutoCADCommandDispatcher
{
    internal static class DrawingEdit
    {
        public static string SpaceName(Database database)
        {
            var modelSpaceId = SymbolUtilityServices.GetBlockModelSpaceId(database);
            return database.CurrentSpaceId == modelSpaceId ? "Model" : "Paper";
        }

        public static Transaction Top(Database database)
        {
            var transaction = database.TransactionManager.TopTransaction;
            if (transaction == null)
            {
                throw new AutoCadCommandException("No active transaction.");
            }

            return transaction;
        }

        public static void AssignLayer(Entity entity, string layer, Database database)
        {
            var table = (LayerTable)Top(database).GetObject(database.LayerTableId, OpenMode.ForRead);
            if (!table.Has(layer))
            {
                throw new InvalidParamsException($"Layer '{layer}' was not found.");
            }

            entity.Layer = layer;
        }

        public static void AssignLayerOrDefault(Entity entity, string layer, Database database)
        {
            var table = (LayerTable)Top(database).GetObject(database.LayerTableId, OpenMode.ForRead);
            entity.Layer = table.Has(layer) ? layer : "0";
        }

        public static void AssignLinetype(Entity entity, string linetype, Database database)
        {
            var table = (LinetypeTable)Top(database).GetObject(database.LinetypeTableId, OpenMode.ForRead);
            if (!table.Has(linetype))
            {
                throw new InvalidParamsException($"Linetype '{linetype}' was not found.");
            }

            entity.Linetype = linetype;
        }

        public static void AssignColor(Entity entity, int colorIndex)
        {
            if (colorIndex == 256)
            {
                entity.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
            }
            else if (colorIndex == 0)
            {
                entity.Color = Color.FromColorIndex(ColorMethod.ByBlock, 0);
            }
            else
            {
                entity.Color = Color.FromColorIndex(ColorMethod.ByAci, (short)colorIndex);
            }
        }

        public static Entity OpenEntity(Database database, string handle, OpenMode mode)
        {
            ObjectId id;
            try
            {
                var value = Convert.ToInt64(handle, 16);
                id = database.GetObjectId(false, new Handle(value), 0);
            }
            catch (Exception ex) when (ex is FormatException
                || ex is OverflowException
                || ex is ArgumentException
                || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                // GetObjectId throws eUnknownHandle when the drawing has no such handle.
                throw new InvalidParamsException($"Object '{handle}' was not found.", ex);
            }

            if (id.IsNull || !id.IsValid)
            {
                throw new InvalidParamsException($"Object '{handle}' was not found.");
            }

            DBObject obj;
            try
            {
                obj = Top(database).GetObject(id, mode, false);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                throw new InvalidParamsException($"Object '{handle}' was not found.", ex);
            }

            if (!(obj is Entity entity))
            {
                throw new InvalidParamsException($"Object '{handle}' is not an entity.");
            }

            return entity;
        }

        public static string Append(Database database, Entity entity)
        {
            var transaction = Top(database);
            var space = (BlockTableRecord)transaction.GetObject(database.CurrentSpaceId, OpenMode.ForWrite);
            space.AppendEntity(entity);
            transaction.AddNewlyCreatedDBObject(entity, true);
            return entity.Handle.ToString().ToUpperInvariant();
        }

        public static Polyline CreateLwPolyline(IReadOnlyList<Xyz> vertices, bool closed, string layer, Database database)
        {
            var polyline = new Polyline();
            polyline.Elevation = vertices[0].Z;
            for (var i = 0; i < vertices.Count; i++)
            {
                polyline.AddVertexAt(i, new Point2d(vertices[i].X, vertices[i].Y), 0, 0, 0);
            }

            polyline.Closed = closed;
            if (layer != null)
            {
                AssignLayerOrDefault(polyline, layer, database);
            }

            return polyline;
        }

        public static void AppendTo(BlockTableRecord record, Entity entity, Database database)
        {
            record.AppendEntity(entity);
            Top(database).AddNewlyCreatedDBObject(entity, true);
        }

        public static string AppendLwPolyline(Database database, IReadOnlyList<Xyz> vertices, bool closed, string layer)
        {
            return Append(database, CreateLwPolyline(vertices, closed, layer, database));
        }

        public static object Describe(Entity entity)
        {
            return new
            {
                handle = entity.Handle.ToString().ToUpperInvariant(),
                layer = entity.Layer,
                colorIndex = entity.Color.ColorIndex,
                linetype = entity.Linetype
            };
        }
    }
}
