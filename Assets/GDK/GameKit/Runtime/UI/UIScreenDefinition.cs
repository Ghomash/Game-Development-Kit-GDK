using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/UI Screen Definition")]
    public sealed class UIScreenDefinition : ScriptableObject
    {
        public string id;
        public UIScreen prefab;
        public UIScreenKind kind = UIScreenKind.FullScreen;
        public bool singleton = true;
        public int sortingOrder;
        public bool modal;
        public bool blocksInputUnderneath = true;
        public bool closeOnBack = true;
        public float animationDuration = 0.18f;
        public bool supportsSafeArea = true;
        public bool supportsRTL = true;
        public List<string> requiredServices = new List<string>();
    }
}
