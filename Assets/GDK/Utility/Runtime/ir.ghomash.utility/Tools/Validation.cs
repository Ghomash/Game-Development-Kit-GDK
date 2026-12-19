using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.Utility
{
    public struct ValidationIssue
    {
        public string code;
        public string message;
        public UnityEngine.Object context;
        public ValidationIssue(string code, string message, UnityEngine.Object context = null) { this.code = code; this.message = message; this.context = context; }
    }

    public interface IValidatable
    {
        IEnumerable<ValidationIssue> Validate();
    }

    public static class Validation
    {
        public static bool IsValid(IEnumerable<ValidationIssue> issues, out List<ValidationIssue> errors)
        {
            errors = new List<ValidationIssue>();
            if (issues != null) foreach (var issue in issues) errors.Add(issue);
            return errors.Count == 0;
        }
        public static void Log(IEnumerable<ValidationIssue> issues, string prefix = "Validation")
        {
            if (issues == null) return;
            foreach (var issue in issues) Debug.LogError("[" + prefix + "] " + issue.code + ": " + issue.message, issue.context);
        }
    }
}
