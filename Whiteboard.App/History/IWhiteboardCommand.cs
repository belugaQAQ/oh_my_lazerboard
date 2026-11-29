namespace Whiteboard.App.History
{
    public interface IWhiteboardCommand
    {
        string Description { get; }
        void Execute();
        void Undo();
    }
}
