using UnityEngine;
using Ghomash.GameKit;

namespace Ghomash.GameKit.Samples
{
    public sealed class GameKitExampleGame : MonoBehaviour
    {
        [SerializeField] private string rewardCurrency = "coin";
        [SerializeField] private int rewardAmount = 10;

        public void OnGameplayAction()
        {
            CurrencySystem currency = GameKitRuntime.Service<CurrencySystem>();
            if (currency != null) currency.Add(rewardCurrency, rewardAmount);

            MissionSystem missions = GameKitRuntime.Service<MissionSystem>();
            if (missions != null) missions.Report("play_action", 1f);

            FeedbackManager feedback = GameKitRuntime.Service<FeedbackManager>();
            if (feedback != null) feedback.Play(FeedbackType.Collect, transform.position);
        }
    }
}
