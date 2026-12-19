using System;
using System.Collections.Generic;
using System.Linq;

namespace PeakRallyTaskManagerV6
{
    public static class TaskQueries
    {
        public static IEnumerable<TaskCard> AllCards(TaskBoard board, bool includeArchived = false)
        {
            if (board?.lists == null) yield break;
            foreach (var list in board.lists)
                foreach (var card in list?.cards ?? new List<TaskCard>())
                    if (card != null && (includeArchived || !card.archived)) yield return card;
        }

        public static IEnumerable<TaskCard> Filter(TaskBoard board, string query, bool overdue, bool today, bool highPriority, bool unassigned)
        {
            query = (query ?? "").Trim();
            foreach (var card in AllCards(board))
            {
                if (overdue && !IsOverdue(card)) continue;
                if (today && !IsDueToday(card)) continue;
                if (highPriority && card.priority < TaskPriority.High) continue;
                if (unassigned && !string.IsNullOrWhiteSpace(card.assignee)) continue;
                if (!string.IsNullOrWhiteSpace(query) && !MatchesQuery(card, query)) continue;
                yield return card;
            }
        }

        public static bool MatchesQuery(TaskCard card, string query)
        {
            var clauses = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var raw in clauses)
            {
                var clause = raw.Trim();
                var colon = clause.IndexOf(':');
                if (colon > 0)
                {
                    var key = clause.Substring(0, colon).ToLowerInvariant();
                    var value = clause.Substring(colon + 1).ToLowerInvariant();
                    switch (key)
                    {
                        case "priority": if (!card.priority.ToString().ToLowerInvariant().StartsWith(value)) return false; break;
                        case "type": if (!card.type.ToString().ToLowerInvariant().StartsWith(value)) return false; break;
                        case "assignee": if (!(card.assignee ?? "").ToLowerInvariant().Contains(value)) return false; break;
                        case "tag": if (!(card.labels ?? new List<TaskLabel>()).Any(l => (l?.name ?? "").ToLowerInvariant().Contains(value))) return false; break;
                        case "due": if (value == "today" && !IsDueToday(card)) return false; if (value == "overdue" && !IsOverdue(card)) return false; break;
                        case "blocked": if (value == "true" && !card.blocked) return false; break;
                        case "pinned": if ((value == "true") != card.pinned) return false; break;
                        case "favorite": if ((value == "true") != card.favorite) return false; break;
                        case "has":
                            if (value == "unity" || value == "reference" || value == "ref")
                            { if (card.attachments == null || card.attachments.Count == 0) return false; }
                            else if (value == "checklist")
                            { if (card.checklist == null || card.checklist.Count == 0) return false; }
                            else if (value == "comment" || value == "comments")
                            { if (card.comments == null || card.comments.Count == 0) return false; }
                            break;
                        case "is":
                            if (value == "favorite" && !card.favorite) return false;
                            if (value == "blocked" && !card.blocked) return false;
                            if (value == "pinned" && !card.pinned) return false;
                            break;
                        case "status": if (!string.IsNullOrEmpty(card.statusOverride) && !card.statusOverride.ToLowerInvariant().StartsWith(value)) return false; break;
                        case "milestone": if (!(card.milestoneId ?? "").ToLowerInvariant().Contains(value)) return false; break;
                        case "sprint": if (!(card.sprintId ?? "").ToLowerInvariant().Contains(value)) return false; break;
                        default: if (!FreeText(card, clause)) return false; break;
                    }
                }
                else if (!FreeText(card, clause)) return false;
            }
            return true;
        }

        private static bool FreeText(TaskCard c, string text)
        {
            text = text.ToLowerInvariant();
            return (c.title ?? "").ToLowerInvariant().Contains(text) ||
                   (c.description ?? "").ToLowerInvariant().Contains(text) ||
                   (c.assignee ?? "").ToLowerInvariant().Contains(text) ||
                   (c.attachments ?? new List<TaskAttachment>()).Any(a => (a?.displayName ?? "").ToLowerInvariant().Contains(text));
        }

        public static bool IsDueToday(TaskCard c) => DateTime.TryParse(c.dueDate, out var d) && d.Date == DateTime.Today;
        public static bool IsOverdue(TaskCard c) => DateTime.TryParse(c.dueDate, out var d) && d.Date < DateTime.Today && !c.IsFullyDone;
        public static DateTime ParseDue(string value) => DateTime.TryParse(value, out var d) ? d : DateTime.MaxValue;
    }
}
