using AutoCADCommandModel;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Newtonsoft.Json.Linq;

namespace AutoCADCommandDispatcher.Commands
{
    public sealed class PingCommand : IAutoCadCommand
    {
        public string Method => "autocad.ping";
        public bool RequiresDocument => false;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            return new
            {
                pong = true,
                timestampUtc = DateTime.UtcNow.ToString("o")
            };
        }
    }

    public sealed class GetVersionCommand : IAutoCadCommand
    {
        public string Method => "autocad.getVersion";
        public bool RequiresDocument => false;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            return new
            {
                product = Convert.ToString(Application.GetSystemVariable("PRODUCT")),
                version = Convert.ToString(Application.GetSystemVariable("ACADVER")),
                release = "2024"
            };
        }
    }

    public sealed class GetDocumentInfoCommand : IAutoCadCommand
    {
        public string Method => "autocad.getDocumentInfo";
        public bool RequiresDocument => true;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            var document = context.Document;
            var path = document.Database.Filename ?? "";
            return new
            {
                name = document.Name,
                path,
                isNamed = path.Length > 0 && File.Exists(path),
                insunits = document.Database.Insunits.ToString(),
                space = DrawingEdit.SpaceName(document.Database)
            };
        }
    }

    public sealed class GetLayersCommand : IAutoCadCommand
    {
        public string Method => "autocad.getLayers";
        public bool RequiresDocument => true;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            var database = context.Database;
            var transaction = DrawingEdit.Top(database);
            var table = (LayerTable)transaction.GetObject(database.LayerTableId, OpenMode.ForRead);
            var layers = new List<object>();
            foreach (ObjectId id in table)
            {
                var layer = (LayerTableRecord)transaction.GetObject(id, OpenMode.ForRead);
                layers.Add(new
                {
                    name = layer.Name,
                    isOff = layer.IsOff,
                    isFrozen = layer.IsFrozen,
                    isLocked = layer.IsLocked,
                    colorIndex = layer.Color.ColorIndex,
                    isPlottable = layer.IsPlottable
                });
            }

            return layers;
        }
    }

    public sealed class GetEntitySummaryCommand : IAutoCadCommand
    {
        public string Method => "autocad.getEntitySummary";
        public bool RequiresDocument => true;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            var database = context.Database;
            var transaction = DrawingEdit.Top(database);
            var space = (BlockTableRecord)transaction.GetObject(database.CurrentSpaceId, OpenMode.ForRead);
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var total = 0;
            foreach (ObjectId id in space)
            {
                if (!id.IsValid || id.IsErased)
                {
                    continue;
                }

                if (!(transaction.GetObject(id, OpenMode.ForRead, false) is Entity entity) || entity.IsErased)
                {
                    continue;
                }

                var dxfName = entity.GetRXClass()?.DxfName ?? entity.GetType().Name;
                total++;
                counts.TryGetValue(dxfName, out var count);
                counts[dxfName] = count + 1;
            }

            return new
            {
                total,
                byType = counts,
                space = DrawingEdit.SpaceName(database)
            };
        }
    }

    public sealed class GetSelectionCommand : IAutoCadCommand
    {
        public string Method => "autocad.getSelection";
        public bool RequiresDocument => true;
        public bool MutatesDocument => false;

        public object Execute(CommandContext context, JToken parameters)
        {
            var picked = context.Editor.SelectImplied();
            if (picked == null || picked.Status != PromptStatus.OK || picked.Value == null)
            {
                return new object[0];
            }

            var transaction = DrawingEdit.Top(context.Database);
            var entities = new List<object>();
            foreach (SelectedObject selected in picked.Value)
            {
                if (selected == null || !selected.ObjectId.IsValid)
                {
                    continue;
                }

                if (!(transaction.GetObject(selected.ObjectId, OpenMode.ForRead, false) is Entity entity))
                {
                    continue;
                }

                entities.Add(new
                {
                    handle = entity.Handle.ToString().ToUpperInvariant(),
                    dxfName = entity.GetRXClass()?.DxfName ?? entity.GetType().Name,
                    layer = entity.Layer
                });
            }

            return entities;
        }
    }
}
