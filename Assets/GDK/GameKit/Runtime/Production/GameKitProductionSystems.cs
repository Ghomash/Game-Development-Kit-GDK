using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName="Ghomash/GameKit/Data/Enemy Database")] public sealed class EnemyDatabase : ScriptableObject { public List<GameObject> enemies = new List<GameObject>(); }
    [CreateAssetMenu(menuName="Ghomash/GameKit/Data/Quest Database")] public sealed class QuestDatabase : ScriptableObject { public List<QuestDefinition> quests = new List<QuestDefinition>(); }
    [CreateAssetMenu(menuName="Ghomash/GameKit/Data/Skill Database")] public sealed class SkillDatabase : ScriptableObject { public List<SkillDefinition> skills = new List<SkillDefinition>(); }
    [CreateAssetMenu(menuName="Ghomash/GameKit/Data/Character Database")] public sealed class CharacterDatabase : ScriptableObject { public List<CharacterDefinition> characters = new List<CharacterDefinition>(); }
    [CreateAssetMenu(menuName="Ghomash/GameKit/Data/Balance Configuration")] public sealed class BalanceConfiguration : ScriptableObject { public float globalDifficulty = 1f; public float rewardMultiplier = 1f; public float damageMultiplier = 1f; }
    [Serializable] public sealed class CharacterDefinition { public string id; public string displayName; public int baseHealth = 100; public int baseAttack = 10; }
    [Serializable] public sealed class SkillDefinition { public string id; public string displayName; public int cost; public float cooldown; public string description; }
    [Serializable] public sealed class QuestObjective { public string id; public string description; public int required; public int progress; public bool Complete { get { return progress >= required; } } }
    [CreateAssetMenu(menuName="Ghomash/GameKit/Quest Definition")] public sealed class QuestDefinition : ScriptableObject { public string id; public string title; public bool mainQuest; public string nextQuestId; public List<QuestObjective> objectives = new List<QuestObjective>(); public List<ItemAmount> rewards = new List<ItemAmount>(); public string rewardCurrency = "coin"; public long rewardAmount; }
    public enum QuestStatus { Locked, Active, Completed, Failed }
    [Serializable] public sealed class QuestRuntimeState { public string id; public QuestStatus status; public bool rewardClaimed; public List<QuestObjective> objectives = new List<QuestObjective>(); }
    public sealed class QuestService : GameKitServiceBehaviour, IGameKitSaveParticipant
    {
        public const string Key="quests"; [SerializeField] private QuestDatabase database; private readonly Dictionary<string,QuestRuntimeState> states=new Dictionary<string,QuestRuntimeState>(); public string SaveKey { get { return Key; } } public event Action<QuestRuntimeState> Changed;
        public override void Initialize(GameKitRuntime runtime){base.Initialize(runtime); if(database!=null) foreach(QuestDefinition q in database.quests) if(q!=null&&!states.ContainsKey(q.id)) states[q.id]=new QuestRuntimeState{id=q.id,status=QuestStatus.Locked,objectives=Clone(q.objectives)};}
        public bool CanStart(string id){QuestRuntimeState s=GetState(id);return s!=null&&s.status==QuestStatus.Locked;}
        public bool Start(string id){QuestRuntimeState s=GetState(id); if(!CanStart(id))return false;s.status=QuestStatus.Active;Notify(s);return true;}
        public bool Fail(string id){QuestRuntimeState s=GetState(id);if(s==null||s.status!=QuestStatus.Active)return false;s.status=QuestStatus.Failed;Notify(s);return true;}
        public bool AddProgress(string id,string objectiveId,int amount=1){QuestRuntimeState s=GetState(id);if(s==null||s.status!=QuestStatus.Active)return false;for(int i=0;i<s.objectives.Count;i++)if(s.objectives[i].id==objectiveId)s.objectives[i].progress=Mathf.Min(s.objectives[i].required,s.objectives[i].progress+amount);if(AllComplete(s)){s.status=QuestStatus.Completed;Grant(id);}Notify(s);return true;}
        public QuestRuntimeState GetState(string id){QuestRuntimeState s;return states.TryGetValue(id,out s)?s:null;}
        private void Grant(string id){QuestRuntimeState s=GetState(id);if(s==null||s.rewardClaimed||database==null)return;QuestDefinition q=database.quests.Find(x=>x!=null&&x.id==id);if(q==null)return;InventorySystem inv=GetService<InventorySystem>();if(inv!=null)foreach(ItemAmount r in q.rewards)inv.Add(r.itemId,r.amount);CurrencySystem cur=GetService<CurrencySystem>();if(cur!=null&&q.rewardAmount>0)cur.Add(q.rewardCurrency,q.rewardAmount);s.rewardClaimed=true;if(!string.IsNullOrEmpty(q.nextQuestId)){QuestRuntimeState next=GetState(q.nextQuestId);if(next!=null)next.status=QuestStatus.Active;}}
        private static List<QuestObjective> Clone(List<QuestObjective> source){List<QuestObjective> r=new List<QuestObjective>();if(source!=null)foreach(QuestObjective o in source)if(o!=null)r.Add(new QuestObjective{id=o.id,description=o.description,required=o.required});return r;} private static bool AllComplete(QuestRuntimeState s){foreach(QuestObjective o in s.objectives)if(!o.Complete)return false;return true;}private void Notify(QuestRuntimeState s){if(Changed!=null)Changed(s);}
        public string CaptureJson(){return JsonUtility.ToJson(new ListWrapper<QuestRuntimeState>(new List<QuestRuntimeState>(states.Values)));} public void RestoreJson(string json){ListWrapper<QuestRuntimeState>w=JsonUtility.FromJson<ListWrapper<QuestRuntimeState>>(json);if(w!=null&&w.items!=null){states.Clear();foreach(QuestRuntimeState s in w.items)states[s.id]=s;}}
    }
    [Serializable] public sealed class ListWrapper<T>{public List<T> items;public ListWrapper(List<T> value){items=value;}}
    public sealed class GameKitInputService : GameKitServiceBehaviour
    {
        public Vector2 Move { get { return move == null ? Vector2.zero : move.ReadValue<Vector2>(); } } public bool PausePressed { get { return pause != null && pause.WasPressedThisFrame(); } } [SerializeField] private InputActionReference moveAction; [SerializeField] private InputActionReference pauseAction; private InputAction move; private InputAction pause;
        public override void Initialize(GameKitRuntime runtime){base.Initialize(runtime);move=moveAction==null?null:moveAction.action;pause=pauseAction==null?null:pauseAction.action;if(move!=null)move.Enable();if(pause!=null)pause.Enable();} private void OnDestroy(){if(move!=null)move.Disable();if(pause!=null)pause.Disable();}
    }
    /// <summary>Compatibility facade over GameSceneManager; does not own a second scene-loading path.</summary>
    [Obsolete("Use GameSceneManager.RequestLoad instead.")]
    public sealed class GameKitSceneFlowService : GameKitServiceBehaviour
    {
        public event Action<float> Loading; public event Action<string> Loaded;
        private GameSceneManager manager;
        public void Load(string scene)
        {
            if (manager == null) manager = GetService<GameSceneManager>();
            if (manager == null) { Debug.LogWarning("[GameKit] GameKitSceneFlowService has no GameSceneManager; use GameSceneManager.RequestLoad."); return; }
            manager.LoadingProgress += HandleProgress; manager.SceneLoaded += HandleLoaded;
            manager.RequestLoad(scene, null);
        }
        private void HandleProgress(float value) { if (Loading != null) Loading(value); }
        private void HandleLoaded(string scene) { if (Loaded != null) Loaded(scene); if (manager != null) { manager.LoadingProgress -= HandleProgress; manager.SceneLoaded -= HandleLoaded; } }
    }
    /// <summary>Compatibility facade over AudioManager; no second music source is created.</summary>
    [Obsolete("Use AudioManager.PlayMusic / SetAmbient instead.")]
    public sealed class GameKitMusicService : GameKitServiceBehaviour
    {
        [SerializeField] private List<AudioClip> playlist = new List<AudioClip>(); private int index;
        public void Play(AudioClip clip)
        {
            AudioManager audio = GetService<AudioManager>();
            if (audio == null) { Debug.LogWarning("[GameKit] GameKitMusicService has no AudioManager; route music through AudioManager."); return; }
            audio.PlayMusic(clip, 0.25f);
        }
        public void PlayNext() { if (playlist.Count == 0) return; index = (index + 1) % playlist.Count; Play(playlist[index]); }
    }
    [Serializable] public sealed class PoolEntry { public string id; public GameObject prefab; public int prewarm=4; public int maxSize=32; }
    /// <summary>Compatibility facade over ObjectPoolService. One bounded pool service owns all pooled instances.</summary>
    [Obsolete("Use ObjectPoolService and Configure(prefab, prewarm, maxPooled, maxActive).")]
    public sealed class GameKitPoolService : GameKitServiceBehaviour
    {
        [SerializeField] private List<PoolEntry> entries = new List<PoolEntry>();
        private ObjectPoolService pool;
        private ObjectPoolService Pool { get { if (pool == null) pool = GetService<ObjectPoolService>(); return pool; } }
        public override void Initialize(GameKitRuntime runtime)
        {
            if (IsInitialized) return;
            base.Initialize(runtime);
            if (Pool == null) return;
            foreach (PoolEntry e in entries)
                if (e != null && !string.IsNullOrEmpty(e.id) && e.prefab != null)
                    Pool.Configure(e.prefab, Mathf.Max(0, e.prewarm), Mathf.Max(0, e.maxSize), Mathf.Max(1, e.maxSize));
        }
        public GameObject Get(string id, Vector3 pos, Quaternion rot)
        {
            PoolEntry e = entries.Find(x => x != null && x.id == id);
            if (e == null || e.prefab == null || Pool == null) return null;
            return Pool.Get(e.prefab, pos, rot);
        }
        public void Release(string id, GameObject o) { if (Pool != null) Pool.Release(o); }
        public int Available(string id)
        {
            PoolEntry e = entries.Find(x => x != null && x.id == id);
            return e == null || Pool == null ? 0 : Pool.Available(e.prefab);
        }
    }
}
