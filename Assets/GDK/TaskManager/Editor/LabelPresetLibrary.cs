using System.Collections.Generic;
using UnityEngine;

namespace PeakRallyTaskManagerV6
{
    public readonly struct LabelPreset
    {
        public readonly string Name;
        public readonly Color Color;
        public LabelPreset(string name, Color color) { Name = name; Color = color; }
    }

    public static class LabelPresetLibrary
    {
        public static readonly Color[] DefaultColors =
        {
            new Color(0.90f,0.22f,0.22f), new Color(0.98f,0.48f,0.18f), new Color(0.96f,0.72f,0.16f),
            new Color(0.35f,0.72f,0.42f), new Color(0.22f,0.68f,0.70f), new Color(0.30f,0.55f,0.95f),
            new Color(0.52f,0.40f,0.88f), new Color(0.76f,0.40f,0.82f), new Color(0.90f,0.42f,0.58f),
            new Color(0.50f,0.54f,0.60f), new Color(0.72f,0.70f,0.62f), new Color(0.28f,0.74f,0.48f)
        };
        public static readonly LabelPreset[] Defaults =
        {
            new LabelPreset("Bug", new Color(0.90f, 0.28f, 0.30f)),
            new LabelPreset("Feature", new Color(0.28f, 0.58f, 0.95f)),
            new LabelPreset("Gameplay", new Color(0.35f, 0.72f, 0.48f)),
            new LabelPreset("UI", new Color(0.55f, 0.40f, 0.90f)),
            new LabelPreset("Art", new Color(0.95f, 0.55f, 0.28f)),
            new LabelPreset("Audio", new Color(0.95f, 0.42f, 0.62f)),
            new LabelPreset("Code", new Color(0.25f, 0.72f, 0.78f)),
            new LabelPreset("Physics", new Color(0.72f, 0.52f, 0.28f)),
            new LabelPreset("Level Design", new Color(0.35f, 0.68f, 0.90f)),
            new LabelPreset("QA", new Color(0.52f, 0.74f, 0.32f)),
            new LabelPreset("Performance", new Color(0.95f, 0.72f, 0.20f)),
            new LabelPreset("Polish", new Color(0.75f, 0.45f, 0.80f)),
            new LabelPreset("Important", new Color(0.95f, 0.38f, 0.20f)),
            new LabelPreset("Tech Debt", new Color(0.45f, 0.48f, 0.55f))
        };

        public static int AddMissingToBoard(TaskBoard board)
        {
            if (board == null) return 0;
            if (board.globalLabels == null) board.globalLabels = new List<TaskLabel>();
            int added = 0;
            foreach (var preset in Defaults)
            {
                bool exists = board.globalLabels.Exists(x => x != null && string.Equals(x.name, preset.Name, System.StringComparison.OrdinalIgnoreCase));
                if (exists) continue;
                board.globalLabels.Add(new TaskLabel { name = preset.Name, color = preset.Color });
                added++;
            }
            return added;
        }
    }
}