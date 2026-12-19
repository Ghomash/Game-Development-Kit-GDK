using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Dialog Definition")]
    public class DialogDefinition : ScriptableObject
    {
        public string id;
        public string startNodeId;
        public List<DialogLine> lines = new List<DialogLine>();
        public List<DialogNode> nodes = new List<DialogNode>();

        public bool HasNodes { get { return nodes != null && nodes.Count > 0; } }
    }
}
