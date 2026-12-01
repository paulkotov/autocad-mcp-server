using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;

namespace AutoCADCommandDispatcher
{
    public sealed class CommandContext
    {
        public CommandContext(Document document)
        {
            Document = document;
        }

        public Document Document { get; }
        public Database Database => Document?.Database;
        public Editor Editor => Document?.Editor;
    }
}
