using System;
using Game.App;
using Game.BattleView;
using Game.Quests;
using Game.UiKit;
using UnityEngine;

namespace Game.Results
{
    /// <summary>Puts StopSign over the fights that follow by themselves. The thin part that needs Unity.</summary>
    public sealed class StopFeature : IFeature
    {
        public string Id => "Stop";

        /// <summary>After the fight and what lies over it.</summary>
        public int Order => 20;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Battle) Begin(frame);
        }

        private static async void Begin(SceneFrame frame)
        {
            try
            {
                var words = await Words.LoadAsync();
                if (frame == null) return; // the scene is gone already
                frame.GetComponent<BattleScreen>().WhenReady(() =>
                {
                    if (frame == null || !(StopSign.Of(QuestFight.Now?.Token, words) is { } sign)) return;
                    var screen = KitScreen.Open(frame, sign.Layout, KitSystem.Battle, Way.Fade);
                    screen.Tapped += id =>
                    {
                        if (sign.Tapped(id)) screen.Change(id, sign.Fill);
                    };
                });
            }
            catch (Exception e) { Debug.LogException(e); } // the fight goes on without it, and the page after it has a Stop too
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new StopFeature());
    }
}
