using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Build Profile")]
    public sealed class BuildProfileDefinition : ScriptableObject
    {
        public string profileName = "Android Development";
        public BuildTarget target = BuildTarget.Android;
        public string applicationIdentifier = "net.ghomash.game";
        public string version = "0.1.0";
        public int bundleVersionCode = 1;
        public bool developmentBuild = true;
        public bool autoConnectProfiler;
        public List<string> scenes = new List<string>();
        public string outputPath = "Builds/Game.apk";
    }
}
