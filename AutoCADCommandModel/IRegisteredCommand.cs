namespace AutoCADCommandModel
{
    public interface IRegisteredCommand
    {
        string Method { get; }
        bool RequiresDocument { get; }
        bool MutatesDocument { get; }
    }
}
