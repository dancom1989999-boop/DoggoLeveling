// Which button fires a weapon: any button or stick, with any other one held if you like, or a keyboard key.
using System;
using AoQShared;
using BepInEx.Configuration;
using UnityEngine;
using Raw = OVRInput.RawButton;

namespace DoggoLeveling
{
    internal sealed class Buttons
    {
        internal const string None = "None";
        internal static readonly string[] Names =
        {
            None, "A", "B", "X", "Y", "Left trigger", "Right trigger", "Left grip", "Right grip", "Left stick click", "Right stick click",
            "Left stick up", "Left stick down", "Left stick left", "Left stick right",
            "Right stick up", "Right stick down", "Right stick left", "Right stick right"
        };
        private static readonly Raw[] raw =
        {
            Raw.None, Raw.A, Raw.B, Raw.X, Raw.Y, Raw.LIndexTrigger, Raw.RIndexTrigger, Raw.LHandTrigger, Raw.RHandTrigger, Raw.LThumbstick, Raw.RThumbstick,
            Raw.LThumbstickUp, Raw.LThumbstickDown, Raw.LThumbstickLeft, Raw.LThumbstickRight,
            Raw.RThumbstickUp, Raw.RThumbstickDown, Raw.RThumbstickLeft, Raw.RThumbstickRight
        };

        internal readonly ConfigEntry<string> Press, Hold, Key;
        private bool was;

        internal Buttons(string section, string press, string hold)
        {
            var c = Plugin.Cfg;
            Press = c.Bind(section, "PressButton", press, new ConfigDescription("The controller button that fires it.", new AcceptableValueList<string>(Names)));
            Hold = c.Bind(section, "HoldButton", hold, new ConfigDescription("Must be held down at the same time. None = nothing.", new AcceptableValueList<string>(Names)));
            Key = c.Bind(section, "Key", None, "Keyboard key (a Unity KeyCode name).");
        }

        private string keyWas;
        private KeyCode key;
        /// <summary>The key with this name. Looked up only when the name changes: that is slow work for every frame.</summary>
        internal static KeyCode KeyOf(string name, ref string was, ref KeyCode key)
        {
            if (!ReferenceEquals(name, was)) { was = name; if (!Enum.TryParse(name, true, out key)) key = KeyCode.None; }
            return key;
        }

        private static bool Down(string name)
        {
            int i = Array.IndexOf(Names, name);
            return i > 0 && OVRInput.Get(raw[i]);
        }

        /// <summary>Once per press. Call it every frame. Never while the menu is open, where the same buttons click things.</summary>
        internal bool Pressed()
        {
            bool now = Down(Press.Value) && (Hold.Value == None || Down(Hold.Value))
                || KeyOf(Key.Value, ref keyWas, ref key) != KeyCode.None && Input.GetKey(key) && !Safe.Typing();
            bool pressed = now && !was;
            was = now;
            return pressed && !Menus.Open && !QuestMenu.Points;
        }

        public override string ToString() =>
            Press.Value == None ? Key.Value == None ? "a button you pick in Settings" : "the " + Key.Value + " key"
            : Hold.Value == None || Hold.Value == Press.Value ? Press.Value : Hold.Value + " + " + Press.Value;
    }
}
