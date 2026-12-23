#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace Ghomash.GameKit.Editor.Workbench
{
    public static class GdkWorkbenchSmokeCheck
    {
        // Does not dispatch builders, tests, or other project tools.
        [MenuItem("Ghomash/GDK/QA & Validation/Project/Check Workbench Discovery",false,90)]
        public static void Run()
        {
            var commands=GdkWorkbench.Discover();
            if(commands.Count==0)throw new InvalidOperationException("No GDK menu commands discovered.");
            if(!commands.Any(c=>c.path=="Ghomash/GDK/Assets/Knowledge/Precomputed Asset Browser"))
                throw new InvalidOperationException("Precomputed browser registration not discovered.");
            string[] missingWorkflowPaths = GdkWorkbench.WorkflowPaths.Where(path => !commands.Any(command => command.path == path)).ToArray();
            if (missingWorkflowPaths.Length > 0)
                throw new InvalidOperationException("Missing workflow tools: " + string.Join(", ", missingWorkflowPaths));
            if(commands.GroupBy(c=>c.path).Any(g=>g.Count()>1))throw new InvalidOperationException("Duplicate discovered menu paths.");
            Debug.Log("[GDK Workbench] Discovery check passed. "+commands.Count+" command(s), "+commands.Count(c=>c.legacy)+" legacy route(s). No production tool was dispatched.");
        }
    }
}
#endif
