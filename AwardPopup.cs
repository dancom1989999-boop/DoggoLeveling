// Shows an award the way the game shows its own achievements: its own pop-up, with the name, for 4 seconds.
// Only the pop-up is used. The game's achievements and their number are not touched.
using System.Collections.Generic;
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class AwardPopup
    {
        private const float Shown = 4f;                  // like the game

        private static readonly System.Reflection.FieldInfo fCanvas = Safe.Field(typeof(Achievements), "AchievementCanvas"),
            fText = Safe.Field(typeof(Achievements), "achievementText");
        private static readonly Queue<string> waiting = new Queue<string>();
        private static Achievements game;
        private static float next;

        /// <summary>Several can come at once: they take turns, and more than three are counted together.</summary>
        internal static void Add(List<string> names)
        {
            int one = names.Count > 3 ? 2 : names.Count;
            for (int i = 0; i < one; i++) waiting.Enqueue(names[i]);
            if (names.Count > one) waiting.Enqueue($"{names.Count - one} more awards");
        }

        internal static void Tick()
        {
            if (waiting.Count == 0 || Time.time < next) return;
            next = Time.time + 0.5f;
            if (PlayerManager.instance == null) return;          // not in a level yet
            if (game == null) game = Object.FindObjectOfType<Achievements>();
            var canvas = game != null ? Safe.Get<GameObject>(game, fCanvas) : null;
            var text = game != null ? Safe.Get<TMPro.TMP_Text>(game, fText) : null;
            if (canvas == null || text == null) { Plugin.Show("Award: " + waiting.Dequeue()); next = Time.time + Shown; return; }
            if (canvas.activeSelf) return;               // one of the game's own is on screen
            text.text = waiting.Dequeue();
            canvas.SetActive(true);
            game.Invoke("CancelImage", Shown);
            next = Time.time + Shown + 0.5f;
        }

        internal static void Clear() { game = null; next = 0f; }
    }
}
