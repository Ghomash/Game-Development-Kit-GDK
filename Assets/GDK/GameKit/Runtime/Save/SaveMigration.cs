using System.Collections.Generic;

namespace Ghomash.GameKit
{
    public interface IGameKitSaveMigration
    {
        int FromVersion { get; }
        int ToVersion { get; }
        void Migrate(SaveEnvelope envelope);
    }

    public static class SaveMigrationRegistry
    {
        private static readonly List<IGameKitSaveMigration> migrations = new List<IGameKitSaveMigration>();
        public static void Register(IGameKitSaveMigration migration) { if (migration != null && !migrations.Contains(migration)) migrations.Add(migration); }
        public static void Apply(SaveEnvelope envelope, int targetVersion)
        {
            if (envelope == null) return;
            bool changed = true;
            while (envelope.formatVersion < targetVersion && changed)
            {
                changed = false;
                for (int i = 0; i < migrations.Count; i++)
                {
                    IGameKitSaveMigration migration = migrations[i];
                    if (migration.FromVersion == envelope.formatVersion && migration.ToVersion <= targetVersion)
                    {
                        migration.Migrate(envelope);
                        envelope.formatVersion = migration.ToVersion;
                        changed = true;
                        break;
                    }
                }
            }
        }
    }
}
