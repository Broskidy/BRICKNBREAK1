using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickNBreak
{
    /// <summary>
    /// Keeps the score and combo multiplier. Creates itself the first time anything uses it.
    /// Smash things in quick succession to raise the multiplier; it resets if you pause too long.
    /// Draws a simple on-screen HUD so you can test without building any UI.
    /// </summary>
    [DefaultExecutionOrder(-100)]   // wake up before the Breakables register themselves
    public class ScoreManager : MonoBehaviour
    {
        static ScoreManager instance;
        public static ScoreManager Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("ScoreManager");
                    instance = go.AddComponent<ScoreManager>();
                }
                return instance;
            }
        }

        [Header("Combo multiplier")]
        public float comboWindow = 2.5f;     // seconds between smashes to keep the combo going
        public float multiplierStep = 0.25f; // added per smash in a combo
        public float maxMultiplier = 5f;

        public bool showHud = true;

        public long Score { get; private set; }
        public float Multiplier { get; private set; } = 1f;
        public int ItemsBroken { get; private set; }
        public int ItemsTotal { get; private set; }

        /// <summary>Fired for every smashed item: (item name, points awarded after multiplier).</summary>
        public event Action<string, int> OnItemBroken;

        float lastBreakTime = -999f;

        struct Popup { public string text; public Vector3 worldPos; public float time; }
        readonly List<Popup> popups = new List<Popup>();
        GUIStyle bigStyle, popupStyle;

        void Awake()
        {
            // A manager from the same scene already exists -> we're a duplicate.
            // A manager from a previous (unloading) scene -> replace it so counts start fresh.
            if (instance != null && instance != this && instance.gameObject.scene == gameObject.scene)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        public void RegisterBreakable(Breakable b) => ItemsTotal++;

        public void ItemBroken(Breakable b, Vector3 position)
        {
            if (Time.time - lastBreakTime <= comboWindow)
                Multiplier = Mathf.Min(maxMultiplier, Multiplier + multiplierStep);
            else
                Multiplier = 1f;
            lastBreakTime = Time.time;

            int awarded = Mathf.RoundToInt(b.points * Multiplier);
            Score += awarded;
            ItemsBroken++;
            popups.Add(new Popup { text = $"{b.displayName} +{awarded}", worldPos = position, time = Time.time });
            OnItemBroken?.Invoke(b.displayName, awarded);
        }

        void Update()
        {
            if (Multiplier > 1f && Time.time - lastBreakTime > comboWindow) Multiplier = 1f;
        }

        void OnGUI()
        {
            if (!showHud) return;
            if (bigStyle == null)
            {
                bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
                popupStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }

            Shadowed(new Rect(20, 15, 600, 40), $"SCORE  {Score:N0}", bigStyle, Color.white);
            Color multColour = Multiplier > 1f ? new Color(1f, 0.8f, 0.1f) : Color.white;
            Shadowed(new Rect(20, 50, 600, 40), $"x{Multiplier:0.00}", bigStyle, multColour);
            Shadowed(new Rect(20, 85, 600, 40), $"Smashed {ItemsBroken} / {ItemsTotal}", popupStyle, Color.white, TextAnchor.UpperLeft);

            var cam = Camera.main;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                float age = Time.time - popups[i].time;
                if (age > 1.4f || cam == null) { popups.RemoveAt(i); continue; }
                Vector3 sp = cam.WorldToScreenPoint(popups[i].worldPos + Vector3.up * (0.5f + age));
                if (sp.z < 0) continue;
                var c = new Color(1f, 0.85f, 0.2f, 1f - age / 1.4f);
                Shadowed(new Rect(sp.x - 150, Screen.height - sp.y - 15, 300, 30), popups[i].text, popupStyle, c);
            }
        }

        static void Shadowed(Rect r, string text, GUIStyle style, Color colour, TextAnchor? anchor = null)
        {
            var old = style.alignment;
            if (anchor.HasValue) style.alignment = anchor.Value;
            style.normal.textColor = new Color(0, 0, 0, colour.a * 0.7f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            style.normal.textColor = colour;
            GUI.Label(r, text, style);
            style.alignment = old;
        }
    }
}
