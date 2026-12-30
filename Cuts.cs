// My blades on a boss of this mod, by the rules of Attack on Quest itself. The same as blade_cut in world.c of the Quest version.
// The game's rules (ArmouredLegLeft, FemaleController, LeftSwordVibration): a cut counts when the blade goes in, not while it stays there. The damage is how fast the blade
// is, without any least speed. A blade that is used up does nothing. Every cut wears it, two on armour and six on a weak spot, and the number is the game's own.
using AoQShared;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Cuts
    {
        internal const int Armour = 2, Weak = 6;
        internal enum Who { Frost, Beast, Mountain, Rusk, Ape, Eren, Jaw, Colossal, Past }      // Past: a place of one of them where nothing counts
        private static readonly float[] touched = new float[20];
        private static readonly Vector3[] edge = new Vector3[5];

        /// <summary>Five points along my blade, from the handle to the tip. False: there is no blade that can cut.</summary>
        internal static bool Edge(PlayerManager pm, int h, out Vector3[] points)
        {
            points = edge;
            var blade = h == 0 ? pm.leftBlade : pm.rightBlade;
            if (blade == null || !blade.activeInHierarchy || StaticVariables.killed || StaticVariables.grabbed) return false;
            if (h == 0 ? StaticVariables.leftBladeEmpty : StaticVariables.rightBladeEmpty) return false;
            var t = blade.transform;
            Vector3 a, b;
            if (t.childCount > 1 && t.GetChild(0).name.EndsWith("BaseLoc") && t.GetChild(1).name.EndsWith("EndLoc")) { a = t.GetChild(0).position; b = t.GetChild(1).position; }
            else
            {
                var r = blade.GetComponentInChildren<Renderer>();
                var c = r != null ? r.bounds.center : t.position;
                var half = (c - t.position).normalized * 0.5f;
                a = c - half; b = c + half;
            }
            for (int i = 0; i < 5; i++) edge[i] = Vector3.Lerp(a, b, i * 0.25f);
            return true;
        }
        internal static int Force(int h) => Mathf.FloorToInt(Mathf.Clamp(h == 0 ? StaticVariables.leftForce : StaticVariables.rightForce, 0f, 1000000f));

        /// <summary>My blade is in it right now. True only when it has just gone in, and fast enough to do anything at all.</summary>
        internal static bool In(Who who, int h)
        {
            int k = (int)who * 2 + h;
            bool fresh = Time.time - touched[k] > 0.12f;
            if (fresh && Force(h) < 1) return false;
            touched[k] = Time.time;
            return fresh;
        }

        /// <summary>The cut counts: the blade wears off and the game shows its number.</summary>
        internal static void Done(PlayerManager pm, int h, int force, int wear)
        {
            if (h == 0) StaticVariables.leftBladeHealth -= wear; else StaticVariables.rightBladeHealth -= wear;
            Arms.Buzz(h == 0, 0.8f, 0.08f);
            var p = pm.scorePopup != null ? pm.scorePopup.GetComponent<ScorePopup>() : null;
            if (p != null) p.DisplayScore(force); else Plugin.Show(force.ToString());
        }
    }
}
