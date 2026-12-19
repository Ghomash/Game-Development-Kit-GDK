using System;

namespace PeakRallyTaskManagerV6
{
    public enum TaskChangeKind
    {
        Unknown, Created, Updated, Deleted, Moved, BoardChanged, ListChanged, FilterChanged, SelectionChanged
    }

    public readonly struct TaskChangeEvent
    {
        public readonly TaskChangeKind Kind;
        public readonly TaskCard Card;
        public readonly TaskList List;
        public readonly TaskBoard Board;

        public TaskChangeEvent(TaskChangeKind kind, TaskCard card = null, TaskList list = null, TaskBoard board = null)
        {
            Kind = kind;
            Card = card;
            List = list;
            Board = board;
        }
    }

    public static class TaskEventBus
    {
        public static event Action<TaskChangeEvent> Changed;
        public static void Publish(TaskChangeEvent evt) => Changed?.Invoke(evt);
    }
}
