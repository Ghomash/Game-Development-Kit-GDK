using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Tutorial Definition")]
    public sealed class TutorialDefinition : ScriptableObject
    {
        public string id = "main_tutorial";
        public string startStepId;
        public bool allowSkip = true;
        public bool showOnce = true;
        public int version = 1;
        public List<TutorialStep> steps = new List<TutorialStep>();
    }
}
