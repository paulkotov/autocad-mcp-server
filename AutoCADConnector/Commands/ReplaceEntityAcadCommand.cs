using AutoCADCommandDispatcher.Commands;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace AutoCADConnector.Commands
{
    public sealed class ReplaceEntityAcadCommand
    {
        [CommandMethod("ENTITYREPLACE", CommandFlags.Modal)]
        public void Replace()
        {
            var document = AcadApp.DocumentManager.MdiActiveDocument;
            if (document == null)
            {
                return;
            }

            var editor = document.Editor;
            var source = editor.GetEntity(new PromptEntityOptions("\nВыберите заменяемый объект: "));
            if (source.Status != PromptStatus.OK)
            {
                return;
            }

            var sample = editor.GetEntity(new PromptEntityOptions("\nВыберите образец замены: "));
            if (sample.Status != PromptStatus.OK)
            {
                return;
            }

            if (source.ObjectId == sample.ObjectId)
            {
                editor.WriteMessage("\nОбразец и заменяемый объект должны быть разными.");
                return;
            }

            using (document.LockDocument())
            using (var transaction = document.Database.TransactionManager.StartTransaction())
            {
                try
                {
                    var sourceEntity = (Entity)transaction.GetObject(source.ObjectId, OpenMode.ForRead);
                    var sampleEntity = (Entity)transaction.GetObject(sample.ObjectId, OpenMode.ForRead);
                    var outcome = ReplaceEntityCommand.Run(
                        document.Database,
                        sourceEntity.Handle.ToString(),
                        sampleEntity.Handle.ToString());
                    transaction.Commit();
                    editor.WriteMessage(outcome.Cancelled
                        ? "\nОтменено."
                        : $"\nЗаменено объектов: {outcome.Replaced}.");
                }
                catch (System.Exception ex)
                {
                    editor.WriteMessage("\n" + ex.Message);
                }
            }
        }
    }
}
