using AutoCADCommandModel;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;

namespace AutoCADCommandDispatcher.Commands
{
    public sealed class CreateLineCommand : IAutoCadCommand
    {
        public string Method => "autocad.createLine";
        public bool RequiresDocument => true;
        public bool MutatesDocument => true;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = LineParameters.Parse(parameters);
            var line = new Line(
                new Point3d(parsed.Start.X, parsed.Start.Y, parsed.Start.Z),
                new Point3d(parsed.End.X, parsed.End.Y, parsed.End.Z));
            if (parsed.Layer != null)
            {
                DrawingEdit.AssignLayerOrDefault(line, parsed.Layer, context.Database);
            }

            return new { handle = DrawingEdit.Append(context.Database, line) };
        }
    }

    public sealed class CreatePolylineCommand : IAutoCadCommand
    {
        public string Method => "autocad.createPolyline";
        public bool RequiresDocument => true;
        public bool MutatesDocument => true;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = PolylineParameters.Parse(parameters);
            return new { handle = DrawingEdit.AppendLwPolyline(context.Database, parsed.Points, parsed.Closed, parsed.Layer) };
        }
    }

    public sealed class CreateRectangleCommand : IAutoCadCommand
    {
        public string Method => "autocad.createRectangle";
        public bool RequiresDocument => true;
        public bool MutatesDocument => true;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = RectangleParameters.Parse(parameters);
            return new { handle = DrawingEdit.AppendLwPolyline(context.Database, parsed.Vertices(), true, parsed.Layer) };
        }
    }

    public sealed class CreateBlockCommand : IAutoCadCommand
    {
        public string Method => "autocad.createBlock";
        public bool RequiresDocument => true;
        public bool MutatesDocument => true;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = BlockParameters.Parse(parameters);
            var database = context.Database;
            var transaction = DrawingEdit.Top(database);
            var blocks = (BlockTable)transaction.GetObject(database.BlockTableId, OpenMode.ForWrite);
            var record = OpenOrCreateBlock(blocks, parsed.Name, transaction);
            ClearBlock(record, transaction);

            var polyline = DrawingEdit.CreateLwPolyline(
                parsed.LocalPoints,
                parsed.Contour.Closed,
                parsed.Contour.Layer,
                database);
            DrawingEdit.AppendTo(record, polyline, database);

            var text = CreateCenteredText(parsed, database);
            DrawingEdit.AppendTo(record, text, database);
            text.AdjustAlignment(database);

            var reference = new BlockReference(
                new Point3d(parsed.BasePoint.X, parsed.BasePoint.Y, parsed.BasePoint.Z),
                record.ObjectId);
            if (parsed.Contour.Layer != null)
            {
                DrawingEdit.AssignLayerOrDefault(reference, parsed.Contour.Layer, database);
            }

            return new { handle = DrawingEdit.Append(database, reference), name = record.Name };
        }

        private static BlockTableRecord OpenOrCreateBlock(BlockTable blocks, string name, Transaction transaction)
        {
            if (blocks.Has(name))
            {
                var existing = (BlockTableRecord)transaction.GetObject(blocks[name], OpenMode.ForWrite);
                if (existing.IsLayout || existing.IsAnonymous || existing.IsFromExternalReference)
                {
                    throw new InvalidParamsException($"Block '{name}' cannot be redefined.");
                }

                return existing;
            }

            var created = new BlockTableRecord { Name = name, Origin = Point3d.Origin };
            blocks.Add(created);
            transaction.AddNewlyCreatedDBObject(created, true);
            return created;
        }

        private static void ClearBlock(BlockTableRecord record, Transaction transaction)
        {
            foreach (ObjectId id in record)
            {
                transaction.GetObject(id, OpenMode.ForWrite).Erase();
            }
        }

        private static DBText CreateCenteredText(BlockParameters parsed, Database database)
        {
            var position = new Point3d(
                parsed.LocalTextPosition.X,
                parsed.LocalTextPosition.Y,
                parsed.LocalTextPosition.Z);
            var text = new DBText
            {
                TextString = parsed.Text,
                Height = parsed.Height,
                HorizontalMode = TextHorizontalMode.TextCenter,
                VerticalMode = TextVerticalMode.TextVerticalMid,
                AlignmentPoint = position,
                Position = position
            };
            if (parsed.Contour.Layer != null)
            {
                DrawingEdit.AssignLayerOrDefault(text, parsed.Contour.Layer, database);
            }

            return text;
        }
    }

    public sealed class CreateCircleCommand : IAutoCadCommand
    {
        public string Method => "autocad.createCircle";
        public bool RequiresDocument => true;
        public bool MutatesDocument => true;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = CircleParameters.Parse(parameters);
            var circle = new Circle(
                new Point3d(parsed.Center.X, parsed.Center.Y, parsed.Center.Z),
                Vector3d.ZAxis,
                parsed.Radius);
            if (parsed.Layer != null)
            {
                DrawingEdit.AssignLayerOrDefault(circle, parsed.Layer, context.Database);
            }

            return new { handle = DrawingEdit.Append(context.Database, circle) };
        }
    }

    public sealed class CreateTextCommand : IAutoCadCommand
    {
        public string Method => "autocad.createText";
        public bool RequiresDocument => true;
        public bool MutatesDocument => true;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = TextParameters.Parse(parameters);
            var text = new DBText
            {
                Position = new Point3d(parsed.Position.X, parsed.Position.Y, parsed.Position.Z),
                Height = parsed.Height,
                TextString = parsed.Text
            };
            if (parsed.Layer != null)
            {
                DrawingEdit.AssignLayerOrDefault(text, parsed.Layer, context.Database);
            }

            return new { handle = DrawingEdit.Append(context.Database, text) };
        }
    }

    public sealed class SetEntityPropertiesCommand : IAutoCadCommand
    {
        public string Method => "autocad.setEntityProperties";
        public bool RequiresDocument => true;
        public bool MutatesDocument => true;

        public object Execute(CommandContext context, JToken parameters)
        {
            var parsed = EntityPropertiesParameters.Parse(parameters);
            var entity = DrawingEdit.OpenEntity(context.Database, parsed.Handle, OpenMode.ForWrite);
            if (parsed.Layer != null)
            {
                DrawingEdit.AssignLayer(entity, parsed.Layer, context.Database);
            }

            if (parsed.ColorIndex.HasValue)
            {
                DrawingEdit.AssignColor(entity, parsed.ColorIndex.Value);
            }

            if (parsed.Linetype != null)
            {
                DrawingEdit.AssignLinetype(entity, parsed.Linetype, context.Database);
            }

            return DrawingEdit.Describe(entity);
        }
    }

    public static class BuiltinCommands
    {
        public static void Register(CommandRegistry registry)
        {
            registry.Register(new PingCommand());
            registry.Register(new GetVersionCommand());
            registry.Register(new GetDocumentInfoCommand());
            registry.Register(new GetLayersCommand());
            registry.Register(new GetEntitySummaryCommand());
            registry.Register(new GetSelectionCommand());
            registry.Register(new GetLayoutsCommand());
            registry.Register(new QueryEntitiesCommand());
            registry.Register(new GetEntityCommand());
            registry.Register(new FindTextCommand());
            registry.Register(new CreateLineCommand());
            registry.Register(new CreatePolylineCommand());
            registry.Register(new CreateRectangleCommand());
            registry.Register(new CreateBlockCommand());
            registry.Register(new CreateCircleCommand());
            registry.Register(new CreateTextCommand());
            registry.Register(new SetEntityPropertiesCommand());
            registry.Register(new ReplaceEntityCommand());
        }
    }
}
