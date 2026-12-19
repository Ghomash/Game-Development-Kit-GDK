using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ghomash.GameKit
{
    public enum GameKitAiOperationMode { Plan, DryRun, Execute }
    public enum GameKitAiOperationRisk { Low, Medium, High }

    [Serializable]
    public sealed class GameKitAiOperation
    {
        public string id;
        public string action;
        public string target;
        public GameKitAiOperationMode mode = GameKitAiOperationMode.Plan;
        public GameKitAiOperationRisk risk = GameKitAiOperationRisk.Low;
        public string requestedAtUtc;
    }

    [Serializable]
    public sealed class GameKitAiAuditRecord
    {
        public string operationId;
        public string action;
        public string target;
        public string mode;
        public string risk;
        public string status;
        public string message;
        public string timestampUtc;
    }

    public sealed class GameKitAiWorkflow : GameKitServiceBehaviour
    {
        private readonly List<GameKitAiAuditRecord> records = new List<GameKitAiAuditRecord>();
        public IReadOnlyList<GameKitAiAuditRecord> Records { get { return records; } }

        public GameKitAiAuditRecord Record(GameKitAiOperation operation, string status, string message)
        {
            if (operation == null) return null;
            GameKitAiAuditRecord record = new GameKitAiAuditRecord
            {
                operationId = operation.id,
                action = operation.action,
                target = operation.target,
                mode = operation.mode.ToString(),
                risk = operation.risk.ToString(),
                status = status,
                message = message,
                timestampUtc = DateTime.UtcNow.ToString("O")
            };
            records.Add(record);
            GameKitLogger.Info("AI", operation.id + " " + status + " " + message);
            return record;
        }

        public bool CanExecute(GameKitAiOperation operation)
        {
            if (operation == null || operation.mode != GameKitAiOperationMode.Execute) return false;
            return operation.risk != GameKitAiOperationRisk.High || Debug.isDebugBuild;
        }
    }
}
