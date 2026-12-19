#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeakRallyTaskManagerV6
{
    public static class TaskSearchService
    {
        public static List<TaskCard> Search(string query)
        {
            var result = new List<TaskCard>();
            var terms = (query ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var board in TaskDataManager.Data.boards ?? new List<TaskBoard>())
            foreach (var list in board.lists ?? new List<TaskList>())
            foreach (var card in list.cards ?? new List<TaskCard>())
                if (card != null && Matches(card, terms)) result.Add(card);
            return result;
        }
        private static bool Matches(TaskCard card, string[] terms)
        {
            string text = string.Join(" ", new[] { card.title, card.description, card.assignee, card.dueDate, card.type.ToString(), card.priority.ToString(), string.Join(" ", card.labels.Select(x => x == null ? "" : x.name)) }).ToLowerInvariant();
            foreach (var raw in terms)
            {
                string term = raw.ToLowerInvariant();
                if (term.StartsWith("type:") && !card.type.ToString().ToLowerInvariant().Contains(term.Substring(5))) return false;
                else if (term.StartsWith("priority:") && !card.priority.ToString().ToLowerInvariant().Contains(term.Substring(9))) return false;
                else if (term.StartsWith("assignee:") && !(card.assignee ?? "").ToLowerInvariant().Contains(term.Substring(9))) return false;
                else if (!term.Contains(":") && !text.Contains(term)) return false;
            }
            return true;
        }
    }
}
#endif
