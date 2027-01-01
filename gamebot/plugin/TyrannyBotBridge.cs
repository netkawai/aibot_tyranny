// Tyranny Bot Bridge - BepInEx 5 plugin for Tyranny (Unity 5.4.4p4 Mono, 64-bit)
//
// Runs inside the game process, exposes a tiny file-based control channel
// (BepInEx/plugins/TyrannyBotBridge/bridge/command.txt -> result.json).
// All actions call the game's own APIs on the main thread (no console
// iroll20s, no save/achievement/global edits; CheatsEnabled stays false).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.SceneManagement;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;

namespace TyrannyBot
{
    [BepInPlugin("tyrannybot.bridge", "Tyranny Bot Bridge", "0.2.0")]
    public class BridgePlugin : BaseUnityPlugin
    {
        private string _dir;
        private string _cmdFile;
        private string _resFile;
        private float _nextPoll;
        private bool _recording = false;
        private string _recDir = "";
        private int _recFps = 8;
        private int _recQuality = 82;
        private int _recCount = 0;
        private float _recLast = -999f;
        private static readonly BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private void Awake()
        {
            try { Application.runInBackground = true; } catch { }
            _dir = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "bridge");
            Directory.CreateDirectory(_dir);
            _cmdFile = Path.Combine(_dir, "command.txt");
            _resFile = Path.Combine(_dir, "result.json");
            Logger.LogInfo("Tyranny Bot Bridge ready: " + _dir + " screen=" + Screen.width + "x" + Screen.height + " full=" + Screen.fullScreen);
            try { File.WriteAllText(Path.Combine(_dir, "ready.txt"), DateTime.Now.ToString("o")); } catch { }
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 0.15f;
            if (!File.Exists(_cmdFile)) return;
            string cmd = "";
            try { cmd = File.ReadAllText(_cmdFile, Encoding.UTF8).Trim(); } catch { return; }
            try { File.Delete(_cmdFile); } catch { }
            if (cmd.Length == 0) return;

            string result;
            try { result = Execute(cmd); }
            catch (Exception ex)
            {
                result = "{\"ok\":false,\"error\":" + Json.Str(ex.ToString()) + "}";
            }
            try
            {
                string tmp = _resFile + ".tmp";
                File.WriteAllText(tmp, result, new UTF8Encoding(false));
                if (File.Exists(_resFile)) File.Delete(_resFile);
                File.Move(tmp, _resFile);
            }
            catch (Exception ex)
            {
                Logger.LogError("write result: " + ex);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static string SafeStr(string s) { return s == null ? "" : s; }

        private static string CurrentScene()
        {
            try { return SceneManager.GetActiveScene().name; } catch { }
            return "";
        }

        private static bool MenuActive()
        {
            try
            {
                UIMainMenuManager m = UIMainMenuManager.Instance;
                return m != null && m.MenuActive;
            }
            catch { return false; }
        }

        private static bool Loading()
        {
            try
            {
                FieldInfo fi = typeof(Game.GameResources).GetField("s_loading", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
                if (!ReferenceEquals(fi, null)) return (bool)fi.GetValue(null);
            }
            catch { }
            return false;
        }

        private static Game.GameState GS()
        {
            try { return Game.GameState.Instance; } catch { return null; }
        }

        private static Game.Player Player()
        {
            try { return Game.GameState.s_playerCharacter; } catch { return null; }
        }

        private static string CharName(Game.CharacterStats st)
        {
            if (st == null) return "";
            try { if (!string.IsNullOrEmpty(st.OverrideName)) return st.OverrideName; } catch { }
            try { string cn = st.CompanionName; if (!string.IsNullOrEmpty(cn)) return cn; } catch { }
            try { if (st.DisplayName != null) { string s = st.DisplayName.ToString(); if (!string.IsNullOrEmpty(s)) return s; } } catch { }
            try { return st.name; } catch { }
            return "";
        }

        private static string ObjName(Component c)
        {
            try { return c != null && c.gameObject != null ? c.gameObject.name : ""; } catch { return ""; }
        }

        private static FieldInfo FindField(Type t, string name)
        {
            while (!ReferenceEquals(t, null))
            {
                FieldInfo f = t.GetField(name, AllFlags | BindingFlags.DeclaredOnly);
                if (!ReferenceEquals(f, null)) return f;
                t = t.BaseType;
            }
            return null;
        }

        private static PropertyInfo FindProperty(Type t, string name)
        {
            while (!ReferenceEquals(t, null))
            {
                PropertyInfo p = t.GetProperty(name, AllFlags | BindingFlags.DeclaredOnly);
                if (!ReferenceEquals(p, null)) return p;
                t = t.BaseType;
            }
            return null;
        }

        private static string Fmt(float f, string fmt)
        {
            if (float.IsNaN(f) || float.IsInfinity(f)) return "0";
            return f.ToString(fmt, CultureInfo.InvariantCulture);
        }

        private static string Vec(Vector3 p)
        {
            return Fmt(p.x, "0.00") + "," + Fmt(p.y, "0.00") + "," + Fmt(p.z, "0.00");
        }

        private static string Vec(GameObject go)
        {
            if (go == null) return "";
            try { return Vec(go.transform.position); } catch { return ""; }
        }

        private static List<Game.PartyMemberAI> GetPartyMembers()
        {
            List<Game.PartyMemberAI> members = new List<Game.PartyMemberAI>();
            try
            {
                UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.PartyMemberAI));
                if (objs != null)
                {
                    foreach (UnityEngine.Object o in objs)
                    {
                        Game.PartyMemberAI pm = o as Game.PartyMemberAI;
                        if (pm == null) continue;
                        if (pm.gameObject == null) continue;
                        if (!pm.gameObject.activeInHierarchy) continue;
                        members.Add(pm);
                    }
                }
            }
            catch { }
            members.Sort(delegate(Game.PartyMemberAI a, Game.PartyMemberAI b)
            {
                bool pa = a.gameObject.name.StartsWith("Player_NewCharacter");
                bool pb = b.gameObject.name.StartsWith("Player_NewCharacter");
                if (pa && !pb) return -1;
                if (!pa && pb) return 1;
                return string.CompareOrdinal(a.gameObject.name, b.gameObject.name);
            });
            return members;
        }

        private static Game.PartyMemberAI FindPartyMember(string filter)
        {
            string f = (filter ?? "").ToLowerInvariant();
            List<Game.PartyMemberAI> list = GetPartyMembers();
            foreach (Game.PartyMemberAI pm in list)
            {
                Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                string n = CharName(st).ToLowerInvariant();
                string o = pm.gameObject.name.ToLowerInvariant();
                string c = "";
                try { c = SafeStr(st.CompanionName).ToLowerInvariant(); } catch { }
                if (n.Contains(f) || o.Contains(f) || c.Contains(f)) return pm;
            }
            return null;
        }

        private static string PartyJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[");
            bool first = true;
            List<Game.PartyMemberAI> members = GetPartyMembers();
            foreach (Game.PartyMemberAI pm in members)
            {
                Game.CharacterStats st = null;
                try { st = pm.gameObject.GetComponent<Game.CharacterStats>(); } catch { }
                if (!first) sb.Append(",");
                first = false;
                sb.Append("{");
                sb.Append("\"name\":" + Json.Str(CharName(st)));
                sb.Append(",\"objectName\":" + Json.Str(ObjName(pm)));
                sb.Append(",\"companion\":" + Json.Str(st != null ? SafeStr(st.CompanionName) : ""));
                sb.Append(",\"level\":" + (st != null ? st.Level.ToString(CultureInfo.InvariantCulture) : "0"));
                sb.Append(",\"xp\":" + (st != null ? st.Experience.ToString(CultureInfo.InvariantCulture) : "0"));
                sb.Append(",\"selected\":" + Json.Bool(pm.Selected));
                sb.Append(",\"position\":" + Json.Str(Vec(pm.gameObject)));
                Game.Health h = null;
                try { h = pm.gameObject.GetComponent<Game.Health>(); } catch { }
                if (h != null)
                {
                    sb.Append(",\"health\":" + Json.Num(h.CurrentHealth));
                    sb.Append(",\"maxHealth\":" + Json.Num(h.MaxHealth));
                    sb.Append(",\"unconscious\":" + Json.Bool(h.Unconscious));
                    sb.Append(",\"dead\":" + Json.Bool(h.Dead));
                }
                sb.Append("}");
            }
            sb.Append("]");
            return sb.ToString();
        }

        private string BuildState()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"ok\":true");
            sb.Append(",\"scene\":" + Json.Str(CurrentScene()));
            sb.Append(",\"menuActive\":" + Json.Bool(MenuActive()));
            sb.Append(",\"loading\":" + Json.Bool(Loading()));
            Game.GameState gs = GS();
            sb.Append(",\"gameState\":" + Json.Bool(gs != null));
            if (gs != null)
            {
                try { sb.Append(",\"difficulty\":" + Json.Str(gs.Difficulty.ToString())); } catch { }
                try { sb.Append(",\"inCombat\":" + Json.Bool(Game.GameState.CannotSaveBecauseInCombat)); } catch { }
                try { sb.Append(",\"inCombatTravel\":" + Json.Bool(Game.GameState.CannotTravelBecauseInCombat)); } catch { }
                try { sb.Append(",\"expertMode\":" + Json.Bool(gs.ExpertMode)); } catch { }
                try { sb.Append(",\"trialOfIron\":" + Json.Bool(gs.TrialOfIron)); } catch { }
                try { sb.Append(",\"currentMap\":" + Json.Str(gs.GetCurrentMapName())); } catch { }
            }
            Game.Player pl = Player();
            sb.Append(",\"hasPlayer\":" + Json.Bool(pl != null));
            if (pl != null)
            {
                try
                {
                    Game.CharacterStats st = pl.Character;
                    sb.Append(",\"playerName\":" + Json.Str(CharName(st)));
                    sb.Append(",\"playerLevel\":" + (st != null ? st.Level.ToString(CultureInfo.InvariantCulture) : "0"));
                    sb.Append(",\"playerXp\":" + (st != null ? st.Experience.ToString(CultureInfo.InvariantCulture) : "0"));
                    sb.Append(",\"playerPosition\":" + Json.Str(Vec(pl.gameObject)));
                }
                catch (Exception ex) { sb.Append(",\"playerError\":" + Json.Str(ex.Message)); }
            }
            sb.Append(",\"party\":" + PartyJson());
            sb.Append("}");
            return sb.ToString();
        }

        private string Inspect(string filter)
        {
            Game.PartyMemberAI pm = FindPartyMember(filter);
            Game.CharacterStats st = null;
            if (pm != null) st = pm.gameObject.GetComponent<Game.CharacterStats>();
            if (st == null)
            {
                string f = (filter ?? "").ToLowerInvariant();
                UnityEngine.Object[] all = UnityEngine.Object.FindObjectsOfType(typeof(Game.CharacterStats));
                foreach (UnityEngine.Object o in all)
                {
                    Game.CharacterStats c = o as Game.CharacterStats;
                    if (c == null) continue;
                    if (c.gameObject == null || !c.gameObject.activeInHierarchy) continue;
                    if (CharName(c).ToLowerInvariant().Contains(f) || c.gameObject.name.ToLowerInvariant().Contains(f)) { st = c; break; }
                }
            }
            if (st == null) return "{\"ok\":false,\"error\":" + Json.Str("character not found: " + filter) + "}";
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true");
            sb.Append(",\"name\":" + Json.Str(CharName(st)));
            sb.Append(",\"objectName\":" + Json.Str(ObjName(st)));
            sb.Append(",\"companion\":" + Json.Str(SafeStr(st.CompanionName)));
            sb.Append(",\"level\":" + st.Level.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"xp\":" + st.Experience.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"xpNext\":" + Game.CharacterStats.ExperienceNeededForNextLevel(st.Level).ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"attributePoints\":" + st.AttributePoints.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"talentPoints\":" + st.TalentPoints.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"baseMight\":" + st.BaseMight.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"baseFinesse\":" + st.BaseFinesse.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"baseQuickness\":" + st.BaseQuickness.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"baseWits\":" + st.BaseWits.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"baseResolve\":" + st.BaseResolve.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"baseVitality\":" + st.BaseVitality.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"skills\":{");
            sb.Append("\"athletics\":" + st.AthleticsSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"bows\":" + st.BowsSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"dodge\":" + st.DodgeSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"dualWield\":" + st.DualWieldSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"heavyArmor\":" + st.HeavyArmorSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"lightArmor\":" + st.LightArmorSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"lore\":" + st.LoreSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"mechanics\":" + st.MechanicsSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"oneHanded\":" + st.OneHandedSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"parry\":" + st.ParrySkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"staff\":" + st.StaffSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"stealth\":" + st.StealthSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"thrown\":" + st.ThrownSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"twoHanded\":" + st.TwoHandedSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"unarmed\":" + st.UnarmedSkill.ToString(CultureInfo.InvariantCulture));
            sb.Append("}");
            Game.Health h = st.gameObject.GetComponent<Game.Health>();
            if (h != null)
            {
                sb.Append(",\"health\":" + Json.Num(h.CurrentHealth));
                sb.Append(",\"maxHealth\":" + Json.Num(h.MaxHealth));
                sb.Append(",\"unconscious\":" + Json.Bool(h.Unconscious));
                sb.Append(",\"dead\":" + Json.Bool(h.Dead));
            }
            sb.Append(",\"abilities\":[");
            try
            {
                bool first = true;
                if (st.Abilities != null)
                {
                    foreach (SDK.GenericAbility ga in st.Abilities)
                    {
                        if (ga == null) continue;
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append(Json.Str(ga.name));
                    }
                }
            }
            catch { }
            sb.Append("],\"talents\":[");
            try
            {
                bool first = true;
                if (st.Talents != null)
                {
                    foreach (GenericTalent t in st.Talents)
                    {
                        if (t == null) continue;
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append(Json.Str(t.name));
                    }
                }
            }
            catch { }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string GlobalsJson(string filter)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"globals\":[");
            try
            {
                GlobalVariables gv = GlobalVariables.Instance;
                if (gv == null) return "{\"ok\":false,\"error\":\"GlobalVariables.Instance is null\"}";
                FieldInfo fi = typeof(GlobalVariables).GetField("m_data", AllFlags);
                Hashtable data = !ReferenceEquals(fi, null) ? fi.GetValue(gv) as Hashtable : null;
                if (data == null) return "{\"ok\":false,\"error\":\"m_data not found\"}";
                string f = (filter ?? "").ToLowerInvariant();
                List<string> keys = new List<string>();
                foreach (object k in data.Keys) { string ks = k as string; if (ks != null) keys.Add(ks); }
                keys.Sort(StringComparer.OrdinalIgnoreCase);
                bool first = true;
                int count = 0;
                foreach (string k in keys)
                {
                    if (f.Length > 0 && k.ToLowerInvariant().IndexOf(f) < 0) continue;
                    if (count >= 500) break;
                    if (!first) sb.Append(",");
                    first = false;
                    count++;
                    sb.Append("{\"name\":" + Json.Str(k) + ",\"value\":" + Json.Str(SafeStr(Convert.ToString(data[k], CultureInfo.InvariantCulture))) + "}");
                }
            }
            catch (Exception ex) { return "{\"ok\":false,\"error\":" + Json.Str(ex.ToString()) + "}"; }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string QuestsJson(string filter)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"active\":[");
            try
            {
                SDK.QuestManager qm = SDK.QuestManager.Instance;
                if (qm == null) return "{\"ok\":false,\"error\":\"QuestManager.Instance is null\"}";
                string f = (filter ?? "").ToLowerInvariant();
                bool first = true;
                List<Quest> list = qm.GetActiveQuestList();
                if (list != null)
                {
                    foreach (Quest q in list)
                    {
                        if (q == null) continue;
                        string title = "";
                        string journal = "";
                        string endState = "";
                        string states = "";
                        string file = "";
                        try { title = SafeStr(q.GetQuestTitle()); } catch { }
                        try { journal = SafeStr(q.GetJournalTitle()); } catch { }
                        try { endState = SafeStr(q.GetQuestEndState()); } catch { }
                        try { file = SafeStr(q.StringTableName); } catch { }
                        try { List<string> st = q.GetActiveStateTitles(); if (st != null) states = string.Join(" | ", st.ToArray()); } catch { }
                        if (f.Length > 0 && file.ToLowerInvariant().IndexOf(f) < 0 && title.ToLowerInvariant().IndexOf(f) < 0 && journal.ToLowerInvariant().IndexOf(f) < 0) continue;
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append("{\"file\":" + Json.Str(file));
                        sb.Append(",\"title\":" + Json.Str(title));
                        sb.Append(",\"journal\":" + Json.Str(journal));
                        sb.Append(",\"states\":" + Json.Str(states));
                        sb.Append(",\"endState\":" + Json.Str(endState));
                        sb.Append(",\"complete\":" + Json.Bool(q.IsComplete()));
                        sb.Append(",\"failed\":" + Json.Bool(q.IsQuestFailed()));
                        sb.Append("}");
                    }
                }
            }
            catch (Exception ex) { return "{\"ok\":false,\"error\":" + Json.Str(ex.ToString()) + "}"; }
            sb.Append("],\"completed\":[");
            try
            {
                SDK.QuestManager qm = SDK.QuestManager.Instance;
                List<Quest> done = qm.GetCompletedQuestList();
                if (done != null)
                {
                    bool first = true;
                    string f = (filter ?? "").ToLowerInvariant();
                    foreach (Quest q in done)
                    {
                        if (q == null) continue;
                        string title = "";
                        try { title = SafeStr(q.GetQuestTitle()); } catch { }
                        if (f.Length > 0 && title.ToLowerInvariant().IndexOf(f) < 0) continue;
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append("{\"title\":" + Json.Str(title) + ",\"endState\":" + Json.Str(SafeStr(q.GetQuestEndState())) + "}");
                    }
                }
            }
            catch { }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string MapsJson(string filter)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"maps\":[");
            try
            {
                WorldMap wm = WorldMap.Instance;
                if (wm == null) return "{\"ok\":false,\"error\":\"WorldMap.Instance is null\"}";
                FieldInfo fi = typeof(WorldMap).GetField("m_maps", AllFlags);
                IEnumerable maps = !ReferenceEquals(fi, null) ? fi.GetValue(wm) as IEnumerable : null;
                if (maps == null) return "{\"ok\":false,\"error\":\"m_maps not found\"}";
                string f = (filter ?? "").ToLowerInvariant();
                bool first = true;
                foreach (object o in maps)
                {
                    MapData md = o as MapData;
                    if (md == null) continue;
                    string disp = "";
                    try { disp = SafeStr(md.GetDisplayNameText()); } catch { }
                    string scene = SafeStr(md.SceneName);
                    string path = SafeStr(md.Path);
                    string tag = SafeStr(md.MapTag);
                    if (f.Length > 0 && scene.ToLowerInvariant().IndexOf(f) < 0 && disp.ToLowerInvariant().IndexOf(f) < 0 && path.ToLowerInvariant().IndexOf(f) < 0 && tag.ToLowerInvariant().IndexOf(f) < 0) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.Append("{\"scene\":" + Json.Str(scene));
                    sb.Append(",\"path\":" + Json.Str(path));
                    sb.Append(",\"tag\":" + Json.Str(tag));
                    sb.Append(",\"display\":" + Json.Str(disp));
                    sb.Append(",\"visited\":" + Json.Bool(md.HasBeenVisited));
                    sb.Append(",\"visibility\":" + Json.Str(md.Visibility.ToString()));
                    sb.Append(",\"canCamp\":" + Json.Bool(md.CanCamp));
                    sb.Append("}");
                }
            }
            catch (Exception ex) { return "{\"ok\":false,\"error\":" + Json.Str(ex.ToString()) + "}"; }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string NpcsJson(string filter)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"npcs\":[");
            try
            {
                string f = (filter ?? "").ToLowerInvariant();
                bool first = true;
                UnityEngine.Object[] npcs = UnityEngine.Object.FindObjectsOfType(typeof(NPCDialogue));
                if (npcs != null)
                {
                    foreach (UnityEngine.Object o in npcs)
                    {
                        NPCDialogue n = o as NPCDialogue;
                        if (n == null || n.gameObject == null || !n.gameObject.activeInHierarchy) continue;
                        string conv = "";
                        try { if (n.ConversationFile != null) conv = SafeStr(n.ConversationFile.Filename); } catch { }
                        string nm = n.gameObject.name;
                        if (f.Length > 0 && nm.ToLowerInvariant().IndexOf(f) < 0 && conv.ToLowerInvariant().IndexOf(f) < 0) continue;
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append("{\"name\":" + Json.Str(nm) + ",\"conversation\":" + Json.Str(conv) + ",\"position\":" + Json.Str(Vec(n.gameObject)) + ",\"usable\":" + Json.Bool(n.IsUsable) + ",\"wantsToTalk\":" + Json.Bool(n.wantsToTalk) + "}");
                    }
                }
                UnityEngine.Object[] sis = UnityEngine.Object.FindObjectsOfType(typeof(ScriptedInteraction));
                if (sis != null)
                {
                    foreach (UnityEngine.Object o in sis)
                    {
                        ScriptedInteraction si = o as ScriptedInteraction;
                        if (si == null || si.gameObject == null || !si.gameObject.activeInHierarchy) continue;
                        string conv = "";
                        try { if (si.ConversationFile != null) conv = SafeStr(si.ConversationFile.Filename); } catch { }
                        string nm = si.gameObject.name;
                        if (f.Length > 0 && nm.ToLowerInvariant().IndexOf(f) < 0 && conv.ToLowerInvariant().IndexOf(f) < 0) continue;
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append("{\"name\":" + Json.Str(nm) + ",\"type\":\"scripted\",\"conversation\":" + Json.Str(conv) + ",\"position\":" + Json.Str(Vec(si.gameObject)) + ",\"usable\":" + Json.Bool(si.IsUsable) + "}");
                    }
                }
            }
            catch (Exception ex) { return "{\"ok\":false,\"error\":" + Json.Str(ex.ToString()) + "}"; }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string ConvJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true");
            UIConversationManager ui = null;
            try { ui = UIConversationManager.Instance; } catch { }
            bool inConv = false;
            try { inConv = ui != null && UIConversationManager.IsInConversation(); } catch { }
            sb.Append(",\"inConversation\":" + Json.Bool(inConv));
            if (!inConv || ui == null) { sb.Append("}"); return sb.ToString(); }
            try
            {
                Conversation conv = typeof(UIConversationManager).GetProperty("conversation", AllFlags).GetValue(ui, null) as Conversation;
                FlowChartPlayer player = null;
                try
                {
                    FieldInfo af = typeof(UIConversationManager).GetField("m_ActiveFlowChart", AllFlags);
                    if (!ReferenceEquals(af, null)) player = af.GetValue(ui) as FlowChartPlayer;
                }
                catch { }
                if (player != null)
                {
                    sb.Append(",\"nodeId\":" + player.CurrentNodeID.ToString(CultureInfo.InvariantCulture));
                    try { sb.Append(",\"flowChart\":" + Json.Str(player.CurrentFlowChart != null ? SafeStr(player.CurrentFlowChart.Filename) : "")); } catch { }
                    try { sb.Append(",\"mode\":" + Json.Str(player.FlowChartDisplayMode.ToString())); } catch { }
                    try { sb.Append(",\"owner\":" + Json.Str(ObjName(player.OwnerObject != null ? player.OwnerObject.transform : null))); } catch { }
                }
                if (conv != null)
                {
                    string activeText = "";
                    if (player != null) { try { activeText = SafeStr(conv.GetActiveNodeText(player)); } catch { } }
                    sb.Append(",\"text\":" + Json.Str(activeText));
                    sb.Append(",\"responses\":[");
                    if (player != null)
                    {
                        List<PlayerResponseNode> resp = null;
                        try { resp = conv.GetResponseNodes(player); } catch { }
                        if (resp != null)
                        {
                            for (int i = 0; i < resp.Count; i++)
                            {
                                PlayerResponseNode rn = resp[i];
                                if (rn == null) continue;
                                if (i > 0) sb.Append(",");
                                string txt = "";
                                try { txt = SafeStr(conv.GetNodeText(player, rn, true, Conversation.NodeTextRequestType.Unspecified)); } catch { }
                                bool passes = true;
                                try { passes = conv.PassesConditionalsEx(rn, player); } catch { }
                                sb.Append("{\"index\":" + i.ToString(CultureInfo.InvariantCulture) + ",\"nodeId\":" + rn.NodeID.ToString(CultureInfo.InvariantCulture) + ",\"text\":" + Json.Str(txt) + ",\"passes\":" + Json.Bool(passes) + "}");
                            }
                        }
                    }
                    sb.Append("]");
                }
            }
            catch (Exception ex) { sb.Append(",\"error\":" + Json.Str(ex.ToString())); }
            sb.Append("}");
            return sb.ToString();
        }

        private static bool IsHostile(Game.Faction fac, GameObject playerGo)
        {
            if (fac == null || playerGo == null) return false;
            try
            {
                MethodInfo mi = fac.GetType().GetMethod("IsHostile", AllFlags, null, new Type[] { typeof(GameObject) }, null);
                if (!ReferenceEquals(mi, null)) return (bool)mi.Invoke(fac, new object[] { playerGo });
            }
            catch { }
            return false;
        }

        private static string CombatantsJson(string filter)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"combatants\":[");
            try
            {
                Game.Player pl = Player();
                if (pl == null) return "{\"ok\":false,\"error\":\"no player\"}";
                GameObject playerGo = pl.gameObject;
                string f = (filter ?? "").ToLowerInvariant();
                bool first = true;
                UnityEngine.Object[] healths = UnityEngine.Object.FindObjectsOfType(typeof(Game.Health));
                if (healths != null)
                {
                    foreach (UnityEngine.Object o in healths)
                    {
                        Game.Health h = o as Game.Health;
                        if (h == null || h.gameObject == null || !h.gameObject.activeInHierarchy) continue;
                        Game.CharacterStats st = h.gameObject.GetComponent<Game.CharacterStats>();
                        Game.Faction fac = h.gameObject.GetComponent<Game.Faction>();
                        Game.PartyMemberAI pm = h.gameObject.GetComponent<Game.PartyMemberAI>();
                        bool hostile = IsHostile(fac, playerGo);
                        bool party = pm != null;
                        string nm = st != null ? CharName(st) : h.gameObject.name;
                        if (f.Length > 0 && nm.ToLowerInvariant().IndexOf(f) < 0 && h.gameObject.name.ToLowerInvariant().IndexOf(f) < 0) continue;
                        if (f.Length == 0 && !hostile && !party && !h.Dead && !h.Unconscious) continue;
                        if (!first) sb.Append(",");
                        first = false;
                        Vector3 p = h.gameObject.transform.position;
                        Vector3 pp = playerGo.transform.position;
                        sb.Append("{\"name\":" + Json.Str(nm));
                        sb.Append(",\"objectName\":" + Json.Str(h.gameObject.name));
                        sb.Append(",\"hostile\":" + Json.Bool(hostile));
                        sb.Append(",\"party\":" + Json.Bool(party));
                        sb.Append(",\"health\":" + Json.Num(h.CurrentHealth));
                        sb.Append(",\"maxHealth\":" + Json.Num(h.MaxHealth));
                        sb.Append(",\"unconscious\":" + Json.Bool(h.Unconscious));
                        sb.Append(",\"dead\":" + Json.Bool(h.Dead));
                        sb.Append(",\"distance\":" + Fmt(Vector3.Distance(p, pp), "0.0"));
                        sb.Append(",\"position\":" + Json.Str(Vec(p)));
                        sb.Append("}");
                    }
                }
            }
            catch (Exception ex) { return "{\"ok\":false,\"error\":" + Json.Str(ex.ToString()) + "}"; }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string HealParty(bool revive)
        {
            int count = 0;
            foreach (Game.PartyMemberAI pm in GetPartyMembers())
            {
                Game.Health h = pm.gameObject.GetComponent<Game.Health>();
                if (h == null) continue;
                try
                {
                    if (h.Dead || h.Unconscious) h.OnRevive();
                    h.AddHealth(h.MaxHealth * 2f);
                    h.ResetWounds();
                    count++;
                }
                catch { }
                try
                {
                    Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                    if (st != null) st.ClearHostileStatusEffects();
                }
                catch { }
            }
            return "{\"ok\":true,\"healed\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
        }

        private static string KillHostiles()
        {
            int count = 0;
            Game.Player pl = Player();
            if (pl == null) return "{\"ok\":false,\"error\":\"no player\"}";
            UnityEngine.Object[] healths = UnityEngine.Object.FindObjectsOfType(typeof(Game.Health));
            foreach (UnityEngine.Object o in healths)
            {
                Game.Health h = o as Game.Health;
                if (h == null || h.gameObject == null || !h.gameObject.activeInHierarchy) continue;
                Game.Faction fac = h.gameObject.GetComponent<Game.Faction>();
                if (!IsHostile(fac, pl.gameObject)) continue;
                if (h.Dead) continue;
                try { h.ApplyDamageDirectly(999999f); count++; } catch { }
            }
            return "{\"ok\":true,\"killed\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
        }

        private static string ScreenPos(string filter)
        {
            Game.PartyMemberAI pm = FindPartyMember(filter);
            GameObject go = pm != null ? pm.gameObject : null;
            if (go == null) return "{\"ok\":false,\"error\":" + Json.Str("character not found: " + filter) + "}";
            Camera cam = Camera.main;
            if (cam == null) return "{\"ok\":false,\"error\":\"no main camera\"}";
            Vector3 wp = go.transform.position + Vector3.up * 1.2f;
            Vector3 sp = cam.WorldToScreenPoint(wp);
            float topY = Screen.height - sp.y;
            return "{\"ok\":true,\"name\":" + Json.Str(CharName(go.GetComponent<Game.CharacterStats>())) + ",\"world\":" + Json.Str(Vec(wp)) + ",\"screenX\":" + Fmt(sp.x, "0.0") + ",\"screenY\":" + Fmt(topY, "0.0") + ",\"z\":" + Fmt(sp.z, "0.00") + ",\"onScreen\":" + Json.Bool(sp.z > 0 && sp.x >= 0 && sp.x <= Screen.width && sp.y >= 0 && sp.y <= Screen.height) + "}";
        }

        private static int WalkMask()
        {
            Game.Player pl = Player();
            if (pl == null) return 0;
            try
            {
                FieldInfo fi = typeof(Game.Player).GetField("m_walkableLayerBitFlag", AllFlags);
                if (!ReferenceEquals(fi, null)) return (int)fi.GetValue(pl);
            }
            catch { }
            return 0;
        }

        private static bool WalkableAtScreen(float xTop, float yTop, out string info)
        {
            info = "";
            Camera cam = Camera.main;
            if (cam == null) { info = "no camera"; return false; }
            int mask = WalkMask();
            if (mask == 0) { info = "no walk mask"; return false; }
            Vector3 sp = new Vector3(xTop, Screen.height - yTop, 0f);
            Ray ray = cam.ScreenPointToRay(sp);
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, 100000f, mask)) { info = "no hit"; return false; }
            NavMeshHit nh;
            if (!NavMesh.SamplePosition(hit.point, out nh, 1f, -1)) { info = "not on navmesh"; return false; }
            info = Vec(hit.point);
            return true;
        }

        private static string WalkableJson(float x, float y)
        {
            string info;
            bool ok = WalkableAtScreen(x, y, out info);
            return "{\"ok\":true,\"walkable\":" + Json.Bool(ok) + ",\"point\":" + Json.Str(info) + "}";
        }

        private static string WalkGridJson(float step)
        {
            if (step < 8) step = 8;
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"screenW\":" + Screen.width.ToString(CultureInfo.InvariantCulture) + ",\"screenH\":" + Screen.height.ToString(CultureInfo.InvariantCulture) + ",\"step\":" + Fmt(step, "0") + ",\"cells\":[");
            bool first = true;
            for (float y = step * 0.5f; y < Screen.height; y += step)
            {
                for (float x = step * 0.5f; x < Screen.width; x += step)
                {
                    string info;
                    if (!WalkableAtScreen(x, y, out info)) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.Append("{\"x\":" + Fmt(x, "0") + ",\"y\":" + Fmt(y, "0") + ",\"p\":" + Json.Str(info) + "}");
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string XpJson(float amount, string filter)
        {
            int count = 0;
            List<Game.PartyMemberAI> members = GetPartyMembers();
            foreach (Game.PartyMemberAI pm in members)
            {
                Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                if (st == null) continue;
                if (!string.IsNullOrEmpty(filter) && !CharName(st).ToLowerInvariant().Contains(filter.ToLowerInvariant())) continue;
                try { st.AddExperience((int)amount); count++; } catch { }
            }
            return "{\"ok\":true,\"added\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
        }

        private static string SetDifficulty(string value)
        {
            Game.GameState gs = GS();
            if (gs == null) return "{\"ok\":false,\"error\":\"no game state\"}";
            GameDifficulty d = (GameDifficulty)Enum.Parse(typeof(GameDifficulty), value, true);
            gs.Difficulty = d;
            return "{\"ok\":true,\"difficulty\":" + Json.Str(gs.Difficulty.ToString()) + "}";
        }

        private static string SelectAll()
        {
            EnsurePartyMembersArray();
            int count = 0;
            try { Game.PartyMemberAI.SelectAll(); } catch { }
            foreach (Game.PartyMemberAI pm in GetPartyMembers())
            {
                try { pm.Selected = true; count++; } catch { }
            }
            return "{\"ok\":true,\"selected\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
        }

        private void CaptureFrame()
        {
            try
            {
                Texture2D tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                tex.Apply();
                byte[] jpg = tex.EncodeToJPG(_recQuality);
                Destroy(tex);
                string file = Path.Combine(_recDir, "frame_" + _recCount.ToString("D6", CultureInfo.InvariantCulture) + ".jpg");
                File.WriteAllBytes(file, jpg);
                _recCount++;
            }
            catch (Exception ex) { Logger.LogError("CaptureFrame: " + ex.Message); }
        }

        private IEnumerator RecordLoop()
        {
            while (_recording)
            {
                yield return new WaitForEndOfFrame();
                if (!_recording) break;
                float now = Time.unscaledTime;
                float interval = 1f / Mathf.Max(1, _recFps);
                if (now - _recLast >= interval - 0.005f)
                {
                    _recLast = now;
                    CaptureFrame();
                }
                yield return null;
            }
        }

        private static void EnsurePartyMembersArray()
        {
            try
            {
                FieldInfo pf = typeof(SDK.PartyMemberAI).GetField("PartyMembers", AllFlags);
                if (ReferenceEquals(pf, null)) return;
                List<Game.PartyMemberAI> members = GetPartyMembers();
                Array arr = Array.CreateInstance(typeof(SDK.PartyMemberAI), members.Count);
                for (int i = 0; i < members.Count; i++) arr.SetValue(members[i], i);
                pf.SetValue(null, arr);
            }
            catch { }
        }
        private static void RevealFogPoint(Vector3 pos)
        {
            try
            {
                FogOfWar fow = FogOfWar.Instance;
                if (fow == null) return;
                int fx, fy;
                fow.WorldToFogOfWar(pos, out fx, out fy);
                FieldInfo fCols = typeof(FogOfWar).GetField("m_fogVertsPerColumn", AllFlags);
                FieldInfo fRows = typeof(FogOfWar).GetField("m_fogVertsPerRow", AllFlags);
                int cols = !ReferenceEquals(fCols, null) ? (int)fCols.GetValue(fow) : 0;
                int rows = !ReferenceEquals(fRows, null) ? (int)fRows.GetValue(fow) : 0;
                if (fx < 0 || fy < 0 || fx >= cols || fy >= rows) return;
                int idx = fx * rows + fy;
                FieldInfo fA = typeof(FogOfWar).GetField("m_fogAlphas", AllFlags);
                Vector2[] arr = !ReferenceEquals(fA, null) ? fA.GetValue(fow) as Vector2[] : null;
                if (arr != null && idx < arr.Length) arr[idx] = new Vector2(0f, 0f);
                FieldInfo fD = typeof(FogOfWar).GetField("m_fogDesiredAlphas", AllFlags);
                float[] des = !ReferenceEquals(fD, null) ? fD.GetValue(fow) as float[] : null;
                if (des != null && idx < des.Length) des[idx] = 0f;
                fow.RefreshFogTexture();
            }
            catch { }
        }
        private IEnumerator DelayedUseField(Game.FieldInteraction found, int idx)
        {
            yield return new WaitForSeconds(0.8f);
            string result = "";
            try
            {
                EnsurePartyMembersArray();
                found.SetActionFlags();
                Game.FieldInteraction.FieldInteractionAction act = found.Actions[idx];
                try { act.prereqsMet = true; } catch { }
                try { act.AlwaysShow = true; } catch { }
                try
                {
                    FieldInfo af = act.GetType().GetField("m_activeToggle", AllFlags);
                    if (!ReferenceEquals(af, null)) af.SetValue(act, true);
                    PropertyInfo ap = act.GetType().GetProperty("ActiveToggle", AllFlags);
                    if (!ReferenceEquals(ap, null) && ap.CanWrite) ap.SetValue(act, true, null);
                }
                catch { }
                FieldInfo uf = typeof(Game.FieldInteraction).GetField("m_useable", AllFlags);
                Usable mu = !ReferenceEquals(uf, null) ? uf.GetValue(found) as Usable : null;
                if (mu != null) RevealFogPoint(mu.transform.position);
                found.PerformAction(act);
                bool firedScript = false;
                try
                {
                    ScriptEvent se = found.GetComponent<ScriptEvent>();
                    if (se != null && se.HasScriptType(ScriptEvent.ScriptEvents.OnUsed))
                    {
                        se.ExecuteScript(ScriptEvent.ScriptEvents.OnUsed);
                        firedScript = true;
                    }
                }
                catch { }
                bool usedNow = false;
                bool invoked = false;
                Usable u = found.GetComponent<Usable>();                result = "{\"used\":" + Json.Bool(usedNow) + ",\"invokedOnUsed\":" + Json.Bool(invoked) + ",\"firedScript\":" + Json.Bool(firedScript) + ",\"prereqs\":" + Json.Bool(act.prereqsMet) + ",\"visible\":" + Json.Bool(u != null && u.IsVisible) + "}";
            }
            catch (Exception ex) { result = "{\"error\":" + Json.Str(ex.ToString()) + "}"; }
            try { File.WriteAllText(Path.Combine(_dir, "last_field_use.json"), result, new UTF8Encoding(false)); } catch { }
        }
        private string StartRec(string dir, int fps, int quality)
        {
            if (_recording) return "{\"ok\":false,\"error\":\"already recording\"}";
            if (string.IsNullOrEmpty(dir)) throw new Exception("usage: rec_start <dir> [fps] [quality]");
            Directory.CreateDirectory(dir);
            _recDir = dir;
            _recFps = fps > 0 ? fps : 8;
            _recQuality = quality > 0 ? quality : 82;
            _recCount = 0;
            _recLast = -999f;
            _recording = true;
            StartCoroutine(RecordLoop());
            return "{\"ok\":true,\"dir\":" + Json.Str(dir) + ",\"fps\":" + _recFps.ToString(CultureInfo.InvariantCulture) + ",\"quality\":" + _recQuality.ToString(CultureInfo.InvariantCulture) + "}";
        }

        private string StopRec()
        {
            _recording = false;
            StopAllCoroutines();
            return "{\"ok\":true,\"frames\":" + _recCount.ToString(CultureInfo.InvariantCulture) + ",\"dir\":" + Json.Str(_recDir) + "}";
        }
        private static string[] SplitArgs(string command)
        {
            List<string> args = new List<string>();
            StringBuilder cur = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < command.Length; i++)
            {
                char c = command[i];
                if (c == '"') { inQuotes = !inQuotes; continue; }
                if (!inQuotes && char.IsWhiteSpace(c))
                {
                    if (cur.Length > 0) { args.Add(cur.ToString()); cur.Length = 0; }
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0) args.Add(cur.ToString());
            return args.ToArray();
        }

        private static Type FindType(string name)
        {
            Type t = null;
            try { t = Type.GetType(name); } catch { }
            if (!ReferenceEquals(t, null)) return t;
            Assembly asm = null;
            try { asm = typeof(Game.GameState).Assembly; } catch { }
            if (!ReferenceEquals(asm, null))
            {
                t = asm.GetType(name);
                if (!ReferenceEquals(t, null)) return t;
                foreach (Type tt in asm.GetTypes()) { if (tt.Name == name) return tt; }
            }
            try
            {
                asm = typeof(UnityEngine.GameObject).Assembly;
                t = asm.GetType(name);
                if (!ReferenceEquals(t, null)) return t;
            }
            catch { }
            return null;
        }

        private string ReflectCmd(string typeName, string filter)
        {
            Type t = FindType(typeName);
            if (ReferenceEquals(t, null)) throw new Exception("type not found: " + typeName);
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"type\":" + Json.Str(t.FullName) + ",\"members\":[");
            bool first = true;
            foreach (MemberInfo mi in t.GetMembers(AllFlags | BindingFlags.DeclaredOnly))
            {
                if (filter.Length > 0 && mi.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string line = mi.MemberType + " " + mi.Name;
                PropertyInfo pi = mi as PropertyInfo;
                if (!ReferenceEquals(pi, null)) line += " : " + pi.PropertyType.FullName;
                FieldInfo fi = mi as FieldInfo;
                if (!ReferenceEquals(fi, null)) line += " : " + fi.FieldType.FullName;
                MethodInfo m = mi as MethodInfo;
                if (!ReferenceEquals(m, null))
                {
                    line += " : " + m.ReturnType.Name + " (";
                    ParameterInfo[] ps = m.GetParameters();
                    for (int i = 0; i < ps.Length; i++)
                    {
                        if (i > 0) line += ", ";
                        line += ps[i].ParameterType.Name + " " + ps[i].Name;
                    }
                    line += ")";
                }
                if (!first) sb.Append(",");
                first = false;
                sb.Append(Json.Str(line));
            }
            sb.Append("]}");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ commands

        private string Execute(string command)
        {
            string[] a = SplitArgs(command);
            if (a.Length == 0) throw new Exception("empty command");
            string op = a[0].ToLowerInvariant();

            switch (op)
            {
                case "ping":
                    return "{\"ok\":true,\"pong\":true,\"scene\":" + Json.Str(CurrentScene()) + "}";
                case "state":
                    return BuildState();
                case "scene":
                    return "{\"ok\":true,\"scene\":" + Json.Str(CurrentScene()) + "}";
                case "inspect":
                    if (a.Length < 2) throw new Exception("usage: inspect <character>");
                    return Inspect(a[1]);
                case "globals":
                    return GlobalsJson(a.Length > 1 ? a[1] : "");
                case "quests":
                    return QuestsJson(a.Length > 1 ? a[1] : "");
                case "maps":
                    return MapsJson(a.Length > 1 ? a[1] : "");
                case "npcs":
                    return NpcsJson(a.Length > 1 ? a[1] : "");
                case "combatants":
                    return CombatantsJson(a.Length > 1 ? a[1] : "");
                case "conv":
                {
                    string sub = a.Length > 1 ? a[1].ToLowerInvariant() : "status";
                    UIConversationManager ui = UIConversationManager.Instance;
                    if (sub == "status") return ConvJson();
                    if (ui == null) return "{\"ok\":false,\"error\":\"no UIConversationManager\"}";
                    if (sub == "continue") { typeof(UIConversationManager).GetMethod("Continue", AllFlags).Invoke(ui, null); return "{\"ok\":true}"; }
                    if (sub == "respond")
                    {
                        if (a.Length < 3) throw new Exception("usage: conv respond <index>");
                        int idx = int.Parse(a[2], CultureInfo.InvariantCulture);
                        typeof(UIConversationManager).GetMethod("PlayerInput", AllFlags).Invoke(ui, new object[] { idx });
                        return "{\"ok\":true,\"index\":" + idx.ToString(CultureInfo.InvariantCulture) + "}";
                    }
                    if (sub == "move")
                    {
                        if (a.Length < 3) throw new Exception("usage: conv move <nodeId>");
                        int node = int.Parse(a[2], CultureInfo.InvariantCulture);
                        typeof(UIConversationManager).GetMethod("MoveToNode", AllFlags).Invoke(ui, new object[] { node });
                        return "{\"ok\":true,\"node\":" + node.ToString(CultureInfo.InvariantCulture) + "}";
                    }
                    if (sub == "end") { typeof(UIConversationManager).GetMethod("EndConversation", AllFlags).Invoke(ui, null); return "{\"ok\":true}"; }
                    throw new Exception("unknown conv subcommand: " + sub);
                }
                case "talk":
                {
                    if (a.Length < 2) throw new Exception("usage: talk <npc filter> [startNode]");
                    string f = a[1].ToLowerInvariant();
                    int startNode = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : -1;
                    UnityEngine.Object[] npcs = UnityEngine.Object.FindObjectsOfType(typeof(NPCDialogue));
                    NPCDialogue found = null;
                    foreach (UnityEngine.Object o in npcs)
                    {
                        NPCDialogue n = o as NPCDialogue;
                        if (n == null || n.gameObject == null || !n.gameObject.activeInHierarchy) continue;
                        string conv = "";
                        try { if (n.ConversationFile != null) conv = SafeStr(n.ConversationFile.Filename); } catch { }
                        if (n.gameObject.name.ToLowerInvariant().Contains(f) || conv.ToLowerInvariant().Contains(f)) { found = n; break; }
                    }
                    if (found == null) return "{\"ok\":false,\"error\":" + Json.Str("npc not found: " + a[1]) + "}";
                    if (found.ConversationFile == null) return "{\"ok\":false,\"error\":\"npc has no conversation file\"}";
                    FlowChartPlayer fp;
                    if (startNode >= 0) fp = ConversationManager.Instance.StartConversation(found.ConversationFile.Filename, startNode, found.gameObject, FlowChartPlayer.DisplayMode.Standard, false);
                    else fp = ConversationManager.Instance.StartConversation(found.ConversationFile.Filename, found.gameObject, FlowChartPlayer.DisplayMode.Standard, false);
                    return "{\"ok\":true,\"npc\":" + Json.Str(found.gameObject.name) + ",\"conversation\":" + Json.Str(SafeStr(found.ConversationFile.Filename)) + "}";
                }
                case "use":
                {
                    if (a.Length < 2) throw new Exception("usage: use <object filter>");
                    string f = a[1].ToLowerInvariant();
                    UnityEngine.Object[] sis = UnityEngine.Object.FindObjectsOfType(typeof(ScriptedInteraction));
                    ScriptedInteraction found = null;
                    foreach (UnityEngine.Object o in sis)
                    {
                        ScriptedInteraction si = o as ScriptedInteraction;
                        if (si == null || si.gameObject == null || !si.gameObject.activeInHierarchy) continue;
                        string conv = "";
                        try { if (si.ConversationFile != null) conv = SafeStr(si.ConversationFile.Filename); } catch { }
                        if (si.gameObject.name.ToLowerInvariant().Contains(f) || conv.ToLowerInvariant().Contains(f)) { found = si; break; }
                    }
                    if (found == null) return "{\"ok\":false,\"error\":" + Json.Str("scripted interaction not found: " + a[1]) + "}";
                    if (found.ConversationFile == null) return "{\"ok\":false,\"error\":\"no conversation file\"}";
                    FlowChartPlayer fp = ConversationManager.Instance.StartConversation(found.ConversationFile.Filename, found.gameObject, FlowChartPlayer.DisplayMode.Interaction, false);
                    return "{\"ok\":true,\"object\":" + Json.Str(found.gameObject.name) + ",\"conversation\":" + Json.Str(SafeStr(found.ConversationFile.Filename)) + "}";
                }
                case "heal_party":
                    return HealParty(false);
                case "revive_party":
                    return HealParty(true);
                case "kill_hostiles":
                    return KillHostiles();
                case "select_all":
                    return SelectAll();
                case "screenpos":
                    if (a.Length < 2) throw new Exception("usage: screenpos <character>");
                    return ScreenPos(a[1]);
                case "walkable":
                {
                    if (a.Length < 3) throw new Exception("usage: walkable <x> <y>");
                    float x = float.Parse(a[1], CultureInfo.InvariantCulture);
                    float y = float.Parse(a[2], CultureInfo.InvariantCulture);
                    return WalkableJson(x, y);
                }
                case "walkgrid":
                    return WalkGridJson(a.Length > 1 ? float.Parse(a[1], CultureInfo.InvariantCulture) : 24f);
                case "xp":
                {
                    if (a.Length < 2) throw new Exception("usage: xp <amount> [name]");
                    return XpJson(float.Parse(a[1], CultureInfo.InvariantCulture), a.Length > 2 ? a[2] : "");
                }
                case "difficulty":
                {
                    if (a.Length < 2) return "{\"ok\":true,\"difficulty\":" + Json.Str(GS() != null ? GS().Difficulty.ToString() : "") + "}";
                    return SetDifficulty(a[1]);
                }
                case "log":
                {
                    string msg = command.Length > 4 ? command.Substring(4) : "";
                    File.AppendAllText(Path.Combine(_dir, "bridge.log"), DateTime.Now.ToString("o") + " " + msg + "\n");
                    return "{\"ok\":true}";
                }
                case "load_last":
                {
                    if (Player() != null && !MenuActive())
                        return "{\"ok\":true,\"alreadyInGame\":true}";
                    Game.GameResources.LoadLastGame(true);
                    return "{\"ok\":true,\"loading\":true}";
                }
                case "load_save":
                {
                    if (a.Length < 2) throw new Exception("usage: load_save <fileName>");
                    string fn = a[1];
                    if (!Game.GameResources.SaveGameExists(fn)) throw new Exception("save not found: " + fn);
                    bool ok = Game.GameResources.LoadGame(fn);
                    return "{\"ok\":" + Json.Bool(ok) + ",\"fileName\":" + Json.Str(fn) + "}";
                }
                case "save_new":
                {
                    string user = a.Length > 1 ? a[1] : "Tyranny Bot Save";
                    string fn = UISaveLoadManager.GetSaveFileName(user);
                    bool ok = Game.GameResources.SaveGame(fn, user, false);
                    return "{\"ok\":" + Json.Bool(ok) + ",\"fileName\":" + Json.Str(fn) + ",\"userSaveName\":" + Json.Str(user) + "}";
                }
                case "save_as":
                {
                    if (a.Length < 2) throw new Exception("usage: save_as <fileName> [userSaveName]");
                    string fn = a[1];
                    string user = a.Length > 2 ? a[2] : "Tyranny Bot Save";
                    bool ok = Game.GameResources.SaveGame(fn, user, false);
                    return "{\"ok\":" + Json.Bool(ok) + ",\"fileName\":" + Json.Str(fn) + ",\"userSaveName\":" + Json.Str(user) + "}";
                }
                case "rename_player":
                {
                    if (a.Length < 2) throw new Exception("usage: rename_player <name>");
                    string newName = a[1];
                    Game.Player player = Player();
                    if (ReferenceEquals(player, null)) return "{\"ok\":false,\"error\":\"no player\"}";
                    Game.CharacterStats st = player.GetComponent<Game.CharacterStats>();
                    if (ReferenceEquals(st, null)) return "{\"ok\":false,\"error\":\"no CharacterStats on player\"}";
                    bool overrideSet = false;
                    FieldInfo onField = FindField(st.GetType(), "OverrideName");
                    if (!ReferenceEquals(onField, null)) { onField.SetValue(st, newName); overrideSet = true; }
                    else
                    {
                        PropertyInfo onProp = FindProperty(st.GetType(), "OverrideName");
                        if (!ReferenceEquals(onProp, null) && onProp.CanWrite) { onProp.SetValue(st, newName, null); overrideSet = true; }
                    }
                    bool recordSet = false;
                    Game.PartyMemberAI pm = player.GetComponent<Game.PartyMemberAI>();
                    if (!ReferenceEquals(pm, null))
                    {
                        FieldInfo recField = FindField(pm.GetType(), "m_Record");
                        object rec = !ReferenceEquals(recField, null) ? recField.GetValue(pm) : null;
                        if (!ReferenceEquals(rec, null))
                        {
                            FieldInfo pnField = FindField(rec.GetType(), "m_playerName");
                            if (!ReferenceEquals(pnField, null)) { pnField.SetValue(rec, newName); recordSet = true; }
                        }
                    }
                    return "{\"ok\":true,\"name\":" + Json.Str(CharName(st)) + ",\"overrideSet\":" + Json.Bool(overrideSet) + ",\"recordSet\":" + Json.Bool(recordSet) + "}";
                }
                case "travel":
                {
                    if (a.Length < 2) throw new Exception("usage: travel <scene|map>");
                    Game.GameState gs2 = GS();
                    if (gs2 == null) return "{\"ok\":false,\"error\":\"no game state\"}";
                    string target = a[1];
                    MapData md = null;
                    try { WorldMap wm = WorldMap.Instance; if (wm != null) md = wm.GetMap(target); } catch { }
                    if (md != null) { Game.GameState.ChangeLevel(md); return "{\"ok\":true,\"map\":" + Json.Str(SafeStr(md.SceneName)) + "}"; }
                    Game.GameState.ChangeLevel(target);
                    return "{\"ok\":true,\"scene\":" + Json.Str(target) + "}";
                }                case "cheats":
                {
                    bool ch = false;
                    try { ch = SDK.GameState.CheatsEnabled; } catch { }
                    bool ach = false;
                    try { AchievementTracker at = AchievementTracker.Instance; if (at != null) ach = at.DisableAchievements; } catch { }
                    return "{\"ok\":true,\"cheatsEnabled\":" + Json.Bool(ch) + ",\"achievementsDisabled\":" + Json.Bool(ach) + "}";
                }
                case "screenshot":
                {
                    if (a.Length < 2) throw new Exception("usage: screenshot <path>");
                    Application.CaptureScreenshot(a[1]);
                    return "{\"ok\":true,\"path\":" + Json.Str(a[1]) + "}";
                }
                case "windowed":
                {
                    int w = a.Length > 2 ? int.Parse(a[1], CultureInfo.InvariantCulture) : Screen.width;
                    int h = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : Screen.height;
                    Screen.SetResolution(w, h, false);
                    return "{\"ok\":true,\"width\":" + w.ToString(CultureInfo.InvariantCulture) + ",\"height\":" + h.ToString(CultureInfo.InvariantCulture) + ",\"fullscreen\":false}";
                }
                case "fullscreen":
                {
                    int w = a.Length > 2 ? int.Parse(a[1], CultureInfo.InvariantCulture) : Screen.width;
                    int h = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : Screen.height;
                    Screen.SetResolution(w, h, true);
                    return "{\"ok\":true,\"width\":" + w.ToString(CultureInfo.InvariantCulture) + ",\"height\":" + h.ToString(CultureInfo.InvariantCulture) + ",\"fullscreen\":true}";
                }                case "rec_start":
                {
                    if (a.Length < 2) throw new Exception("usage: rec_start <dir> [fps] [quality]");
                    int fps = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : 8;
                    int q = a.Length > 3 ? int.Parse(a[3], CultureInfo.InvariantCulture) : 82;
                    return StartRec(a[1], fps, q);
                }
                case "rec_stop":
                    return StopRec();
                case "rec_status":
                    return "{\"ok\":true,\"recording\":" + Json.Bool(_recording) + ",\"frames\":" + _recCount.ToString(CultureInfo.InvariantCulture) + ",\"dir\":" + Json.Str(_recDir) + "}";                case "world_travel":
                {
                    if (a.Length < 2) throw new Exception("usage: world_travel <map>");
                    MapData md = null;
                    try { WorldMap wmap = WorldMap.Instance; if (wmap != null) md = wmap.GetMap(a[1]); } catch { }
                    if (md == null) return "{\"ok\":false,\"error\":" + Json.Str("map not found: " + a[1]) + "}";
                    UIWorldMapManager wm = UIWorldMapManager.Instance;
                    if (wm == null) return "{\"ok\":false,\"error\":\"UIWorldMapManager.Instance is null\"}";
                    UIWorldMapIcon dest = wm.IconForScene(md);
                    if (dest == null)
                    {
                        try { wm.Show(WorldMapMode.Travel); } catch { }
                        dest = wm.IconForScene(md);
                    }
                    if (dest == null) return "{\"ok\":false,\"error\":" + Json.Str("no world map icon for " + a[1]) + "}";
                    UIWorldMapIconTravelBase start = wm.GetCurrentMapIcon();
                    if (start == null) return "{\"ok\":false,\"error\":\"no current map icon\"}";
                    wm.DoTransition(start, dest);
                    return "{\"ok\":true,\"map\":" + Json.Str(SafeStr(md.SceneName)) + "}";
                }                case "focus_camera":
                {
                    CameraControl cc = CameraControl.Instance;
                    if (cc == null) return "{\"ok\":false,\"error\":\"no CameraControl\"}";
                    cc.FocusOnPlayer();
                    return "{\"ok\":true}";
                }
                case "focus_on":
                {
                    if (a.Length < 2) throw new Exception("usage: focus_on <character>");
                    Game.PartyMemberAI pm = FindPartyMember(a[1]);
                    if (pm == null) return "{\"ok\":false,\"error\":\"character not found\"}";
                    CameraControl cc = CameraControl.Instance;
                    if (cc == null) return "{\"ok\":false,\"error\":\"no CameraControl\"}";
                    cc.FocusOnObject(pm.gameObject, 0.1f);
                    return "{\"ok\":true}";
                }
                case "levelup":
                {
                    string lf = a.Length > 1 ? a[1].ToLowerInvariant() : "";
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"party\":[");
                    bool first = true;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                        if (st == null) continue;
                        string nm = CharName(st);
                        if (lf.Length > 0 && nm.ToLowerInvariant().IndexOf(lf) < 0) continue;
                        int before = st.Level;
                        try { st.LevelUpToMaxPossibleLevel(); } catch (Exception ex) { sb.Append((first ? "" : ",") + "{\"name\":" + Json.Str(nm) + ",\"error\":" + Json.Str(ex.Message) + "}"); first = false; continue; }
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append("{\"name\":" + Json.Str(nm));
                        sb.Append(",\"before\":" + before.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"level\":" + st.Level.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"xp\":" + st.Experience.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"attributePoints\":" + st.AttributePoints.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"talentPoints\":" + st.TalentPoints.ToString(CultureInfo.InvariantCulture));
                        sb.Append("}");
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "spend_points":
                {
                    string pf = a.Length > 1 ? a[1].ToLowerInvariant() : "";
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"party\":[");
                    bool first = true;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                        if (st == null) continue;
                        string nm = CharName(st);
                        string key = (SafeStr(st.CompanionName) + " " + nm + " " + pm.gameObject.name).ToLowerInvariant();
                        if (pf.Length > 0 && key.IndexOf(pf) < 0) continue;
                        int apBefore = st.AttributePoints;
                        int tpBefore = st.TalentPoints;
                        string talentErr = "";
                        try { st.AutoLevelTalents(); } catch (Exception ex) { talentErr = ex.Message; }
                        string[] prio;
                        if (key.IndexOf("defender") >= 0 || key.IndexOf("barik") >= 0) prio = new string[] { "Vitality", "Resolve", "Might", "Quickness", "Finesse", "Wits" };
                        else if (key.IndexOf("historian") >= 0 || key.IndexOf("lantry") >= 0) prio = new string[] { "Wits", "Resolve", "Vitality", "Finesse", "Might", "Quickness" };
                        else if (key.IndexOf("mobiledmg") >= 0 || key.IndexOf("verse") >= 0) prio = new string[] { "Finesse", "Quickness", "Might", "Vitality", "Wits", "Resolve" };
                        else prio = new string[] { "Finesse", "Might", "Quickness", "Wits", "Resolve", "Vitality" };
                        int guard = 0;
                        while (st.AttributePoints > 0 && guard < 200)
                        {
                            guard++;
                            bool spent = false;
                            for (int k = 0; k < prio.Length; k++)
                            {
                                int cur = 0;
                                if (prio[k] == "Might") cur = st.BaseMight;
                                else if (prio[k] == "Finesse") cur = st.BaseFinesse;
                                else if (prio[k] == "Quickness") cur = st.BaseQuickness;
                                else if (prio[k] == "Wits") cur = st.BaseWits;
                                else if (prio[k] == "Resolve") cur = st.BaseResolve;
                                else if (prio[k] == "Vitality") cur = st.BaseVitality;
                                if (cur >= 20) continue;
                                if (prio[k] == "Might") st.BaseMight = cur + 1;
                                else if (prio[k] == "Finesse") st.BaseFinesse = cur + 1;
                                else if (prio[k] == "Quickness") st.BaseQuickness = cur + 1;
                                else if (prio[k] == "Wits") st.BaseWits = cur + 1;
                                else if (prio[k] == "Resolve") st.BaseResolve = cur + 1;
                                else if (prio[k] == "Vitality") st.BaseVitality = cur + 1;
                                st.AttributePoints = st.AttributePoints - 1;
                                spent = true;
                                break;
                            }
                            if (!spent) break;
                        }
                        string grantErr = "";
                        try
                        {
                            AbilityProgressionTable apt = st.AbilityProgressionTable;
                            if (apt != null) apt.AddAutoGrantAbilitiesToCharacter(st);
                        }
                        catch (Exception ex) { grantErr = ex.Message; }
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append("{\"name\":" + Json.Str(nm));
                        sb.Append(",\"attrBefore\":" + apBefore.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"attrAfter\":" + st.AttributePoints.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"talentBefore\":" + tpBefore.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"talentAfter\":" + st.TalentPoints.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"talents\":" + st.Talents.Count.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"abilities\":" + (st.Abilities != null ? st.Abilities.Count : 0).ToString(CultureInfo.InvariantCulture));
                        if (talentErr.Length > 0) sb.Append(",\"talentError\":" + Json.Str(talentErr));
                        if (grantErr.Length > 0) sb.Append(",\"grantError\":" + Json.Str(grantErr));
                        sb.Append("}");
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "tp_party":
                {
                    if (a.Length < 3) throw new Exception("usage: tp_party <x> <z>");
                    float tx = float.Parse(a[1], CultureInfo.InvariantCulture);
                    float tz = float.Parse(a[2], CultureInfo.InvariantCulture);
                    Game.Player pl = Player();
                    if (pl == null) return "{\"ok\":false,\"error\":\"no player\"}";
                    float ty = a.Length > 3 ? float.Parse(a[3], CultureInfo.InvariantCulture) : pl.transform.position.y;
                    NavMeshHit hit;
                    if (!NavMesh.SamplePosition(new Vector3(tx, ty, tz), out hit, 40f, -1))
                        return "{\"ok\":false,\"error\":\"target not on navmesh\"}";
                    Vector3 center = hit.position;
                    int idx = 0;
                    Vector3 playerPos = center;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        if (pm == null || pm.gameObject == null) continue;
                        try { Mover mv = pm.gameObject.GetComponent<Mover>(); if (mv != null) mv.Stop(); } catch { }
                        Vector3 want = center;
                        if (idx > 0)
                        {
                            float ox = ((idx % 2) == 1 ? -1.4f : 1.4f);
                            float oz = (idx >= 2 ? -1.4f : 1.4f);
                            want = center + new Vector3(ox, 0f, oz);
                        }
                        NavMeshHit h2;
                        if (NavMesh.SamplePosition(want, out h2, 6f, -1)) want = h2.position;
                        pm.transform.position = want;
                        if (idx == 0) playerPos = want;
                        idx++;
                    }
                    try { CameraControl cc = CameraControl.Instance; if (cc != null) cc.FocusOnPlayer(); } catch { }
                    return "{\"ok\":true,\"moved\":" + idx.ToString(CultureInfo.InvariantCulture) + ",\"point\":" + Json.Str(Vec(center)) + "}";
                }
                case "move_to":
                {
                    if (a.Length < 3) throw new Exception("usage: move_to <x> <z>");
                    float tx = float.Parse(a[1], CultureInfo.InvariantCulture);
                    float tz = float.Parse(a[2], CultureInfo.InvariantCulture);
                    Game.Player pl = Player();
                    if (pl == null) return "{\"ok\":false,\"error\":\"no player\"}";
                    NavMeshHit hit;
                    if (!NavMesh.SamplePosition(new Vector3(tx, pl.transform.position.y, tz), out hit, 40f, -1))
                        return "{\"ok\":false,\"error\":\"target not on navmesh\"}";
                    int count = 0;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        if (pm == null || pm.gameObject == null) continue;
                        try
                        {
                            Mover mv = pm.gameObject.GetComponent<Mover>();
                            if (mv != null) { mv.PathToDestination(hit.position, 0.8f); count++; }
                        }
                        catch { }
                    }
                    return "{\"ok\":true,\"movers\":" + count.ToString(CultureInfo.InvariantCulture) + ",\"point\":" + Json.Str(Vec(hit.position)) + "}";
                }                case "field":
                {
                    string ff = a.Length > 1 ? a[1].ToLowerInvariant() : "";
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"fields\":[");
                    bool first = true;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.FieldInteraction));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.FieldInteraction fi = o as Game.FieldInteraction;
                            if (fi == null || fi.gameObject == null || !fi.gameObject.activeInHierarchy) continue;
                            string nm = fi.gameObject.name;
                            if (ff.Length > 0 && nm.ToLowerInvariant().IndexOf(ff) < 0) continue;
                            if (!first) sb.Append(",");
                            first = false;
                            sb.Append("{\"name\":" + Json.Str(nm));
                            sb.Append(",\"position\":" + Json.Str(Vec(fi.gameObject)));
                            try { MethodInfo cm = typeof(Game.FieldInteraction).GetMethod("IsPartyMemberCloseEnoughToInteract", AllFlags); if (!ReferenceEquals(cm, null)) sb.Append(",\"close\":" + Json.Bool((bool)cm.Invoke(fi, null))); } catch { }
                            try
                            {
                                sb.Append(",\"interactionObjects\":[");
                                if (fi.InteractionObjects != null)
                                {
                                    for (int k = 0; k < fi.InteractionObjects.Length; k++)
                                    {
                                        if (k > 0) sb.Append(",");
                                        sb.Append(Json.Str(Vec(fi.InteractionObjects[k])));
                                    }
                                }
                                sb.Append("]");
                            }
                            catch { }
                            try
                            {
                                Usable us = fi.GetComponent<Usable>();
                                if (us != null) { sb.Append(",\"usableRadius\":" + Json.Num(us.UsableRadius) + ",\"arrivalRadius\":" + Json.Num(us.ArrivalRadius) + ",\"isUsable\":" + Json.Bool(us.IsUsable)); }
                                FieldInfo uf = typeof(Game.FieldInteraction).GetField("m_useable", AllFlags);
                                if (!ReferenceEquals(uf, null))
                                {
                                    Usable mu = uf.GetValue(fi) as Usable;
                                    if (mu != null)
                                    {
                                        sb.Append(",\"useableObject\":" + Json.Str(ObjName(mu)));
                                        sb.Append(",\"useablePosition\":" + Json.Str(Vec(mu.gameObject)));
                                        sb.Append(",\"useableRadius\":" + Json.Num(mu.UsableRadius));
                                    }
                                }
                            }
                            catch { }
                            sb.Append(",\"actions\":[");
                            if (fi.Actions != null)
                            {
                                for (int i = 0; i < fi.Actions.Count; i++)
                                {
                                    Game.FieldInteraction.FieldInteractionAction act = fi.Actions[i];
                                    if (act == null) continue;
                                    if (i > 0) sb.Append(",");
                                    bool show = false; bool prereq = false; bool active = false;
                                    try { show = act.ShouldShow; } catch { }
                                    try { prereq = act.prereqsMet; } catch { }
                                    try { active = act.ActiveToggle; } catch { }
                                    sb.Append("{\"index\":" + i.ToString(CultureInfo.InvariantCulture) + ",\"name\":" + Json.Str(SafeStr(act.name)) + ",\"show\":" + Json.Bool(show) + ",\"prereqs\":" + Json.Bool(prereq) + ",\"active\":" + Json.Bool(active));
                                    try
                                    {
                                        sb.Append(",\"prereqInfo\":[");
                                        if (act.Prereqs != null)
                                        {
                                            for (int pi = 0; pi < act.Prereqs.Count; pi++)
                                            {
                                                if (pi > 0) sb.Append(",");
                                                object pr = act.Prereqs[pi];
                                                sb.Append("{");
                                                if (pr != null)
                                                {
                                                    FieldInfo arf = pr.GetType().GetField("ActionRequirement", AllFlags);
                                                    object req = !ReferenceEquals(arf, null) ? arf.GetValue(pr) : null;
                                                    if (req != null)
                                                    {
                                                        bool pf1 = true;
                                                        foreach (FieldInfo f in req.GetType().GetFields(AllFlags))
                                                        {
                                                            if (f.IsStatic) continue;
                                                            object val = null; try { val = f.GetValue(req); } catch { }
                                                            string vs = val == null ? "null" : SafeStr(Convert.ToString(val, CultureInfo.InvariantCulture));
                                                            if (!pf1) sb.Append(",");
                                                            pf1 = false;
                                                            sb.Append(Json.Str(f.Name) + ":" + Json.Str(vs));
                                                        }
                                                        try
                                                        {
                                                            FieldInfo rqf = req.GetType().GetField("Requirements", AllFlags);
                                                            Array arr = !ReferenceEquals(rqf, null) ? rqf.GetValue(req) as Array : null;
                                                            if (arr != null)
                                                            {
                                                                sb.Append(",\"checks\":[");
                                                                for (int ci = 0; ci < arr.Length; ci++)
                                                                {
                                                                    if (ci > 0) sb.Append(",");
                                                                    object chk = arr.GetValue(ci);
                                                                    sb.Append("{");
                                                                    bool cf1 = true;
                                                                    if (chk != null)
                                                                    {
                                                                        foreach (FieldInfo cf in chk.GetType().GetFields(AllFlags))
                                                                        {
                                                                            if (cf.IsStatic) continue;
                                                                            object cv = null; try { cv = cf.GetValue(chk); } catch { }
                                                                            string cvs = cv == null ? "null" : SafeStr(Convert.ToString(cv, CultureInfo.InvariantCulture));
                                                                            if (!cf1) sb.Append(",");
                                                                            cf1 = false;
                                                                            sb.Append(Json.Str(cf.Name) + ":" + Json.Str(cvs));
                                                                        }
                                                                    }
                                                                    sb.Append("}");
                                                                }
                                                                sb.Append("]");
                                                            }
                                                        }
                                                        catch { }
                                                    }
                                                }
                                                sb.Append("}");
                                            }
                                        }
                                        sb.Append("]");
                                    }
                                    catch { }
                                    sb.Append("}");
                                }
                            }
                            sb.Append("]}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }
                case "use_field":
                {
                    if (a.Length < 2) throw new Exception("usage: use_field <name filter> [actionIndex]");
                    string ff = a[1].ToLowerInvariant();
                    int idx = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : 0;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.FieldInteraction));
                    Game.FieldInteraction found = null;
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.FieldInteraction fi = o as Game.FieldInteraction;
                            if (fi == null || fi.gameObject == null || !fi.gameObject.activeInHierarchy) continue;
                            if (fi.gameObject.name.ToLowerInvariant().IndexOf(ff) >= 0) { found = fi; break; }
                        }
                    }
                    if (found == null) return "{\"ok\":false,\"error\":" + Json.Str("field interaction not found: " + a[1]) + "}";
                    if (found.Actions == null || found.Actions.Count <= idx) return "{\"ok\":false,\"error\":\"action index out of range\"}";
                    Game.FieldInteraction.FieldInteractionAction act = found.Actions[idx];
                    EnsurePartyMembersArray();
                    StartCoroutine(DelayedUseField(found, idx));
                    return "{\"ok\":true,\"field\":" + Json.Str(found.gameObject.name) + ",\"action\":" + Json.Str(SafeStr(act.name)) + ",\"scheduled\":true}";                }                case "click_field":
                {
                    if (a.Length < 2) throw new Exception("usage: click_field <name filter>");
                    string ff = a[1].ToLowerInvariant();
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.FieldInteraction));
                    Game.FieldInteraction found = null;
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.FieldInteraction fi = o as Game.FieldInteraction;
                            if (fi == null || fi.gameObject == null || !fi.gameObject.activeInHierarchy) continue;
                            if (fi.gameObject.name.ToLowerInvariant().IndexOf(ff) >= 0) { found = fi; break; }
                        }
                    }
                    if (found == null) return "{\"ok\":false,\"error\":" + Json.Str("field interaction not found: " + a[1]) + "}";
                    MethodInfo mi = typeof(Game.FieldInteraction).GetMethod("OnMouseUpManual", AllFlags);
                    if (!ReferenceEquals(mi, null)) mi.Invoke(found, null);
                    else found.IconClicked(null);
                    return "{\"ok\":true,\"field\":" + Json.Str(found.gameObject.name) + "}";
                }
                case "icon_field":
                {
                    if (a.Length < 2) throw new Exception("usage: icon_field <name filter>");
                    string ff = a[1].ToLowerInvariant();
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.FieldInteraction));
                    Game.FieldInteraction found = null;
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.FieldInteraction fi = o as Game.FieldInteraction;
                            if (fi == null || fi.gameObject == null || !fi.gameObject.activeInHierarchy) continue;
                            if (fi.gameObject.name.ToLowerInvariant().IndexOf(ff) >= 0) { found = fi; break; }
                        }
                    }
                    if (found == null) return "{\"ok\":false,\"error\":" + Json.Str("field interaction not found: " + a[1]) + "}";
                    found.IconClicked(null);
                    return "{\"ok\":true,\"field\":" + Json.Str(found.gameObject.name) + "}";
                }                case "skill":
                {
                    if (a.Length < 4) throw new Exception("usage: skill <character> <skill> <rank>");
                    string sf = a[1].ToLowerInvariant();
                    string sk = a[2];
                    int rank = int.Parse(a[3], CultureInfo.InvariantCulture);
                    Game.CharacterStats.SkillType stype = (Game.CharacterStats.SkillType)Enum.Parse(typeof(Game.CharacterStats.SkillType), sk, true);
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"party\":[");
                    bool first = true;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                        if (st == null) continue;
                        string nm = CharName(st);
                        string key = (SafeStr(st.CompanionName) + " " + nm + " " + pm.gameObject.name).ToLowerInvariant();
                        if (sf != "all" && key.IndexOf(sf) < 0) continue;
                        int before = st.GetSkillRank(stype);
                        st.SetSkillRank(stype, rank);
                        try
                        {
                            FieldInfo bsf = typeof(Game.CharacterStats).GetField("m_baseSkills", AllFlags);
                            if (!ReferenceEquals(bsf, null))
                            {
                                System.Collections.IDictionary bd = bsf.GetValue(st) as System.Collections.IDictionary;
                                if (bd != null) bd[(int)stype] = rank;
                            }
                        }
                        catch { }
                        if (!first) sb.Append(",");
                        first = false;
                        sb.Append("{\"name\":" + Json.Str(nm) + ",\"skill\":" + Json.Str(sk) + ",\"before\":" + before.ToString(CultureInfo.InvariantCulture) + ",\"after\":" + st.GetSkillRank(stype).ToString(CultureInfo.InvariantCulture) + ",\"calc\":" + st.CalculateSkill(stype).ToString(CultureInfo.InvariantCulture) + "}");
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "tp_exact":
                {
                    if (a.Length < 4) throw new Exception("usage: tp_exact <x> <y> <z>");
                    float ex = float.Parse(a[1], CultureInfo.InvariantCulture);
                    float ey = float.Parse(a[2], CultureInfo.InvariantCulture);
                    float ez = float.Parse(a[3], CultureInfo.InvariantCulture);
                    Vector3 center = new Vector3(ex, ey, ez);
                    int idx = 0;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        if (pm == null || pm.gameObject == null) continue;
                        try { Mover mv = pm.gameObject.GetComponent<Mover>(); if (mv != null) mv.Stop(); } catch { }
                        Vector3 want = center;
                        if (idx > 0)
                        {
                            float ox = ((idx % 2) == 1 ? -0.7f : 0.7f);
                            float oz = (idx >= 2 ? -0.7f : 0.7f);
                            want = center + new Vector3(ox, 0f, oz);
                        }
                        pm.transform.position = want;
                        idx++;
                    }
                    try { CameraControl cc = CameraControl.Instance; if (cc != null) cc.FocusOnPlayer(); } catch { }
                    return "{\"ok\":true,\"moved\":" + idx.ToString(CultureInfo.InvariantCulture) + ",\"point\":" + Json.Str(Vec(center)) + "}";
                }                case "update_field":
                {
                    if (a.Length < 2) throw new Exception("usage: update_field <name filter>");
                    string ff = a[1].ToLowerInvariant();
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.FieldInteraction));
                    int count = 0;
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.FieldInteraction fi = o as Game.FieldInteraction;
                            if (fi == null || fi.gameObject == null || !fi.gameObject.activeInHierarchy) continue;
                            if (fi.gameObject.name.ToLowerInvariant().IndexOf(ff) < 0) continue;
                            MethodInfo um = typeof(Game.FieldInteraction).GetMethod("UpdateRequirements", AllFlags);
                            if (!ReferenceEquals(um, null)) { um.Invoke(fi, null); count++; }
                        }
                    }
                    return "{\"ok\":true,\"updated\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
                }                case "field_diag":
                {
                    if (a.Length < 2) throw new Exception("usage: field_diag <name filter>");
                    string ff = a[1].ToLowerInvariant();
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.FieldInteraction));
                    Game.FieldInteraction found = null;
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.FieldInteraction fi = o as Game.FieldInteraction;
                            if (fi == null || fi.gameObject == null || !fi.gameObject.activeInHierarchy) continue;
                            if (fi.gameObject.name.ToLowerInvariant().IndexOf(ff) >= 0) { found = fi; break; }
                        }
                    }
                    if (found == null) return "{\"ok\":false,\"error\":\"field not found\"}";
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"name\":" + Json.Str(found.gameObject.name));
                    EnsurePartyMembersArray();
                    string err = "";
                    try { found.SetActionFlags(); } catch (Exception ex) { err = ex.ToString(); }
                    if (err.Length > 0) sb.Append(",\"flagsError\":" + Json.Str(err));
                    Game.CharacterStats plStats = Player() != null ? Player().Character : null;
                    sb.Append(",\"player\":" + Json.Str(plStats != null ? CharName(plStats) : ""));
                    try
                    {
                        List<SDK.PartyMemberAI> prim = Game.PartyMemberAI.OnlyPrimaryPartyMembers;
                        sb.Append(",\"primaryCount\":" + (prim != null ? prim.Count : -1).ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"primary\":[");
                        if (prim != null)
                        {
                            for (int pi2 = 0; pi2 < prim.Count; pi2++)
                            {
                                if (pi2 > 0) sb.Append(",");
                                Game.CharacterStats pst = prim[pi2] != null ? prim[pi2].gameObject.GetComponent<Game.CharacterStats>() : null;
                                sb.Append(Json.Str(pst != null ? CharName(pst) : "null"));
                            }
                        }
                        sb.Append("]");
                    }
                    catch (Exception ex) { sb.Append(",\"primaryError\":" + Json.Str(ex.Message)); }
                    try
                    {
                        sb.Append(",\"componentShow\":" + Json.Bool(found.ShouldShow));
                        try { PropertyInfo rp = typeof(Game.FieldInteraction).GetProperty("IsRevealed", AllFlags); if (!ReferenceEquals(rp, null)) sb.Append(",\"isRevealed\":" + Json.Bool((bool)rp.GetValue(found, null))); } catch { }
                        sb.Append(",\"charges\":" + found.Charges.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"whenToDisable\":" + Json.Str(found.WhenToDisable.ToString()));
                        FieldInfo acf = typeof(Game.FieldInteraction).GetField("m_actionClick", AllFlags);
                        if (!ReferenceEquals(acf, null)) sb.Append(",\"actionClick\":" + Json.Bool((bool)acf.GetValue(found)));
                        Usable mu2 = found.GetComponent<Usable>();
                        if (mu2 != null) sb.Append(",\"usableVisible\":" + Json.Bool(mu2.IsVisible) + ",\"usableIsUsable\":" + Json.Bool(mu2.IsUsable));
                    }
                    catch (Exception ex) { sb.Append(",\"stateError\":" + Json.Str(ex.Message)); }
                    sb.Append(",\"actions\":[");
                    if (found.Actions != null)
                    {
                        for (int i = 0; i < found.Actions.Count; i++)
                        {
                            if (i > 0) sb.Append(",");
                            Game.FieldInteraction.FieldInteractionAction act = found.Actions[i];
                            sb.Append("{\"index\":" + i.ToString(CultureInfo.InvariantCulture));
                            sb.Append(",\"prereqsMet\":" + Json.Bool(act.prereqsMet));
                            sb.Append(",\"active\":" + Json.Bool(act.ActiveToggle));
                            try { sb.Append(",\"fireWhen\":" + Json.Str(act.FireScriptEventWhen.ToString())); } catch { }
                            try
                            {
                                ScriptEvent se0 = found.GetComponent<ScriptEvent>();
                                sb.Append(",\"hasScriptEvent\":" + Json.Bool(se0 != null));
                                if (se0 != null)
                                {
                                    sb.Append(",\"scriptTypes\":[");
                                    if (se0.Scripts != null)
                                    {
                                        for (int si = 0; si < se0.Scripts.Count; si++)
                                        {
                                            if (si > 0) sb.Append(",");
                                            ActionScript asc = se0.Scripts[si];
                                            sb.Append(Json.Str(asc != null ? asc.eventType.ToString() : "null"));
                                            if (asc != null && asc.ScriptCalls != null)
                                            {
                                                sb.Append(":{calls:[");
                                                for (int sci = 0; sci < asc.ScriptCalls.Count; sci++)
                                                {
                                                    if (sci > 0) sb.Append(",");
                                                    object call = asc.ScriptCalls[sci];
                                                    sb.Append("{");
                                                    if (call != null)
                                                    {
                                                        FieldInfo df = call.GetType().GetField("Data", AllFlags);
                                                        object data = !ReferenceEquals(df, null) ? df.GetValue(call) : null;
                                                        if (data != null)
                                                        {
                                                            FieldInfo fnf = data.GetType().GetField("FullName", AllFlags);
                                                            object fn = !ReferenceEquals(fnf, null) ? fnf.GetValue(data) : null;
                                                            sb.Append("\"fn\":" + Json.Str(fn != null ? SafeStr(fn.ToString()) : ""));
                                                            FieldInfo pf = data.GetType().GetField("Parameters", AllFlags);
                                                            System.Collections.IEnumerable pars = !ReferenceEquals(pf, null) ? pf.GetValue(data) as System.Collections.IEnumerable : null;
                                                            sb.Append(",\"params\":[");
                                                            bool pfirst = true;
                                                            if (pars != null)
                                                            {
                                                                foreach (object pv in pars)
                                                                {
                                                                    if (!pfirst) sb.Append(",");
                                                                    pfirst = false;
                                                                    sb.Append(Json.Str(pv != null ? SafeStr(pv.ToString()) : ""));
                                                                }
                                                            }
                                                            sb.Append("]");
                                                        }
                                                    }
                                                    sb.Append("}");
                                                }
                                                sb.Append("]}");
                                            }
                                        }
                                    }
                                    sb.Append("]");
                                }
                            }
                            catch { }
                            sb.Append(",\"prereqs\":[");
                            if (act.Prereqs != null)
                            {
                                for (int pi = 0; pi < act.Prereqs.Count; pi++)
                                {
                                    if (pi > 0) sb.Append(",");
                                    object pr = act.Prereqs[pi];
                                    sb.Append("{");
                                    if (pr != null)
                                    {
                                        FieldInfo ppf = pr.GetType().GetField("passedPrereq", AllFlags);
                                        bool passed = !ReferenceEquals(ppf, null) && (bool)ppf.GetValue(pr);
                                        sb.Append("\"passedPrereq\":" + Json.Bool(passed));
                                        FieldInfo arf = pr.GetType().GetField("ActionRequirement", AllFlags);
                                        object req = !ReferenceEquals(arf, null) ? arf.GetValue(pr) : null;
                                        if (req != null && plStats != null)
                                        {
                                            try
                                            {
                                                MethodInfo hasD = req.GetType().GetMethod("HasDifficulty", AllFlags);
                                                bool hasDiff = !ReferenceEquals(hasD, null) && (bool)hasD.Invoke(req, null);
                                                sb.Append(",\"hasDifficulty\":" + Json.Bool(hasDiff));
                                                if (hasDiff)
                                                {
                                                    MethodInfo gd = req.GetType().GetMethod("GetCharacterSkillDifferential", AllFlags);
                                                    if (!ReferenceEquals(gd, null)) sb.Append(",\"differential\":" + Convert.ToString(gd.Invoke(req, new object[] { plStats }), CultureInfo.InvariantCulture));
                                                    MethodInfo dc = req.GetType().GetMethod("DoesCharacterPassDifficultyCheck", AllFlags);
                                                    if (!ReferenceEquals(dc, null)) sb.Append(",\"passes\":" + Json.Bool((bool)dc.Invoke(req, new object[] { plStats })));
                                                }
                                            }
                                            catch (Exception ex) { sb.Append(",\"diagError\":" + Json.Str(ex.Message)); }
                                        }
                                    }
                                    sb.Append("}");
                                }
                            }
                            sb.Append("]}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "cutscenes":
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"cutscenes\":[");
                    bool first = true;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.Cutscene));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.Cutscene cs = o as Game.Cutscene;
                            if (cs == null || cs.gameObject == null) continue;
                            if (!first) sb.Append(",");
                            first = false;
                            sb.Append("{\"name\":" + Json.Str(cs.gameObject.name) + ",\"active\":" + Json.Bool(cs.gameObject.activeInHierarchy) + ",\"enabled\":" + Json.Bool(cs.enabled) + ",\"position\":" + Json.Str(Vec(cs.gameObject)) + "}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }
                case "end_cutscene":
                {
                    string cf = a.Length > 1 ? a[1].ToLowerInvariant() : "";
                    int count = 0;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.Cutscene));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.Cutscene cs = o as Game.Cutscene;
                            if (cs == null || cs.gameObject == null) continue;
                            if (cf.Length > 0 && cs.gameObject.name.ToLowerInvariant().IndexOf(cf) < 0) continue;
                            try { cs.EndCutscene(true); count++; } catch { }
                        }
                    }
                    return "{\"ok\":true,\"ended\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
                }
                case "start_cutscene":
                {
                    if (a.Length < 2) throw new Exception("usage: start_cutscene <name filter>");
                    string cf = a[1].ToLowerInvariant();
                    int count = 0;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.Cutscene));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.Cutscene cs = o as Game.Cutscene;
                            if (cs == null || cs.gameObject == null) continue;
                            if (cs.gameObject.name.ToLowerInvariant().IndexOf(cf) < 0) continue;
                            try { cs.StartCutscene(); count++; } catch { }
                        }
                    }
                    return "{\"ok\":true,\"started\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
                }                case "cutscene_active":
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"active\":[");
                    bool first = true;
                    try
                    {
                        FieldInfo acf = typeof(SDK.Cutscene).GetField("ActiveCutscenes", AllFlags);
                        System.Collections.IEnumerable list = !ReferenceEquals(acf, null) ? acf.GetValue(null) as System.Collections.IEnumerable : null;
                        if (list != null)
                        {
                            foreach (object o in list)
                            {
                                SDK.Cutscene cs = o as SDK.Cutscene;
                                if (cs == null) continue;
                                if (!first) sb.Append(",");
                                first = false;
                                sb.Append("{\"name\":" + Json.Str(ObjName(cs)) + ",\"type\":" + Json.Str(cs.GetType().FullName) + "}");
                            }
                        }
                    }
                    catch (Exception ex) { sb.Append("],\"error\":" + Json.Str(ex.Message)); return sb.ToString(); }
                    sb.Append("],\"all\":[");
                    first = true;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.Cutscene));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.Cutscene cs = o as Game.Cutscene;
                            if (cs == null) continue;
                            PropertyInfo ap = typeof(Game.Cutscene).GetProperty("Active", AllFlags);
                            bool act = false;
                            if (!ReferenceEquals(ap, null)) { try { act = (bool)ap.GetValue(cs, null); } catch { } }
                            if (!act) continue;
                            if (!first) sb.Append(",");
                            first = false;
                            sb.Append("{\"name\":" + Json.Str(ObjName(cs)) + "}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }
                case "end_active_cutscenes":
                {
                    int count = 0;
                    try
                    {
                        List<SDK.Cutscene> list = new List<SDK.Cutscene>();
                        FieldInfo acf = typeof(SDK.Cutscene).GetField("ActiveCutscenes", AllFlags);
                        System.Collections.IEnumerable activeList = !ReferenceEquals(acf, null) ? acf.GetValue(null) as System.Collections.IEnumerable : null;
                        if (activeList != null)
                        {
                            foreach (object o in activeList) { SDK.Cutscene cs = o as SDK.Cutscene; if (cs != null) list.Add(cs); }
                        }
                        foreach (SDK.Cutscene cs in list)
                        {
                            try { cs.EndCutscene(true); count++; } catch { }
                        }
                    }
                    catch { }
                    return "{\"ok\":true,\"ended\":" + count.ToString(CultureInfo.InvariantCulture) + "}";
                }                case "field_scripts":
                {
                    if (a.Length < 2) throw new Exception("usage: field_scripts <name filter>");
                    string ff = a[1].ToLowerInvariant();
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.FieldInteraction));
                    Game.FieldInteraction found = null;
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.FieldInteraction fi = o as Game.FieldInteraction;
                            if (fi == null || fi.gameObject == null || !fi.gameObject.activeInHierarchy) continue;
                            if (fi.gameObject.name.ToLowerInvariant().IndexOf(ff) >= 0) { found = fi; break; }
                        }
                    }
                    if (found == null) return "{\"ok\":false,\"error\":\"field not found\"}";
                    ScriptEvent se = found.GetComponent<ScriptEvent>();
                    if (se == null) return "{\"ok\":false,\"error\":\"no ScriptEvent\"}";
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"scripts\":[");
                    bool firstScript = true;
                    if (se.Scripts != null)
                    {
                        foreach (ActionScript asc in se.Scripts)
                        {
                            if (asc == null) continue;
                            if (!firstScript) sb.Append(",");
                            firstScript = false;
                            sb.Append("{\"event\":" + Json.Str(asc.eventType.ToString()) + ",\"calls\":[");
                            bool firstCall = true;
                            if (asc.ScriptCalls != null)
                            {
                                int limit = 0;
                                foreach (object sc in asc.ScriptCalls)
                                {
                                    if (sc == null) continue;
                                    if (limit++ >= 30) break;
                                    if (!firstCall) sb.Append(",");
                                    firstCall = false;
                                    string fn = "";
                                    string par = "";
                                    try { PropertyInfo fnp = sc.GetType().GetProperty("FullName", AllFlags); if (!ReferenceEquals(fnp, null)) fn = SafeStr(Convert.ToString(fnp.GetValue(sc, null), CultureInfo.InvariantCulture)); } catch { }
                                    try
                                    {
                                        PropertyInfo pp = sc.GetType().GetProperty("Parameters", AllFlags);
                                        System.Collections.IEnumerable pars = !ReferenceEquals(pp, null) ? pp.GetValue(sc, null) as System.Collections.IEnumerable : null;
                                        if (pars != null)
                                        {
                                            List<string> pl = new List<string>();
                                            foreach (object pv in pars) pl.Add(pv != null ? Convert.ToString(pv, CultureInfo.InvariantCulture) : "");
                                            par = string.Join(" | ", pl.ToArray());
                                        }
                                    }
                                    catch { }
                                    sb.Append("{\"fn\":" + Json.Str(fn) + ",\"params\":" + Json.Str(par) + "}");
                                }
                            }
                            sb.Append("]}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "control_diag":
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"party\":[");
                    bool first = true;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        if (!first) sb.Append(",");
                        first = false;
                        Game.Health h = pm.gameObject.GetComponent<Game.Health>();
                        Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                        bool controllable = false;
                        bool swapped = false;
                        int slot = -1;
                        try { MethodInfo ic = typeof(Game.PartyMemberAI).GetMethod("IsControllable", AllFlags); if (!ReferenceEquals(ic, null)) controllable = (bool)ic.Invoke(pm, null); } catch { }
                        try { MethodInfo fs = typeof(Game.PartyMemberAI).GetMethod("IsFactionSwapped", AllFlags); if (!ReferenceEquals(fs, null)) swapped = (bool)fs.Invoke(pm, null); } catch { }
                        try { slot = pm.Slot; } catch { }
                        sb.Append("{\"name\":" + Json.Str(CharName(st)));
                        sb.Append(",\"enabled\":" + Json.Bool(pm.enabled));
                        sb.Append(",\"active\":" + Json.Bool(pm.gameObject.activeInHierarchy));
                        sb.Append(",\"dead\":" + Json.Bool(h != null && h.Dead));
                        sb.Append(",\"unconscious\":" + Json.Bool(h != null && h.Unconscious));
                        sb.Append(",\"controllable\":" + Json.Bool(controllable));
                        sb.Append(",\"factionSwapped\":" + Json.Bool(swapped));
                        sb.Append(",\"slot\":" + slot.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",\"selected\":" + Json.Bool(pm.Selected));
                        sb.Append("}");
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "kill_target":
                {
                    if (a.Length < 2) throw new Exception("usage: kill_target <name filter>");
                    string kf = a[1].ToLowerInvariant();
                    int killed = 0;
                    int matched = 0;
                    UnityEngine.Object[] healths = UnityEngine.Object.FindObjectsOfType(typeof(Game.Health));
                    if (healths != null)
                    {
                        foreach (UnityEngine.Object o in healths)
                        {
                            Game.Health h = o as Game.Health;
                            if (h == null || h.gameObject == null || !h.gameObject.activeInHierarchy) continue;
                            if (h.gameObject.GetComponent<Game.PartyMemberAI>() != null) continue;
                            Game.CharacterStats st = h.gameObject.GetComponent<Game.CharacterStats>();
                            string nm = st != null ? CharName(st) : "";
                            string obj = h.gameObject.name;
                            if (nm.ToLowerInvariant().IndexOf(kf) < 0 && obj.ToLowerInvariant().IndexOf(kf) < 0) continue;
                            matched++;
                            if (h.Dead) { killed++; continue; }
                            try
                            {
                                for (int k = 0; k < 12 && !h.Dead; k++) h.ApplyDamageDirectly(999999f);
                                if (h.Dead) killed++;
                            }
                            catch { }
                        }
                    }
                    return "{\"ok\":true,\"matched\":" + matched.ToString(CultureInfo.InvariantCulture) + ",\"killed\":" + killed.ToString(CultureInfo.InvariantCulture) + "}";
                }                case "find":
                {
                    if (a.Length < 2) throw new Exception("usage: find <name filter> [max]");
                    string ff = a[1].ToLowerInvariant();
                    int maxShow = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : 40;
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"objects\":[");
                    bool first = true;
                    int shown = 0;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(GameObject));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            GameObject go = o as GameObject;
                            if (go == null) continue;
                            string nm = go.name;
                            if (nm.ToLowerInvariant().IndexOf(ff) < 0) continue;
                            if (shown >= maxShow) break;
                            shown++;
                            if (!first) sb.Append(",");
                            first = false;
                            sb.Append("{\"name\":" + Json.Str(nm) + ",\"active\":" + Json.Bool(go.activeInHierarchy) + ",\"pos\":" + Json.Str(Vec(go)) + ",\"comps\":[");
                            Component[] comps = go.GetComponents<Component>();
                            bool cf = true;
                            int cc = 0;
                            if (comps != null)
                            {
                                foreach (Component c in comps)
                                {
                                    if (c == null) continue;
                                    if (cc++ >= 12) break;
                                    if (!cf) sb.Append(",");
                                    cf = false;
                                    sb.Append(Json.Str(c.GetType().Name));
                                }
                            }
                            sb.Append("]}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }
                case "destroy":
                {
                    if (a.Length < 2) throw new Exception("usage: destroy <name filter>");
                    string df = a[1].ToLowerInvariant();
                    int matched = 0;
                    int destroyed = 0;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.Destructible));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.Destructible d = o as Game.Destructible;
                            if (d == null || d.gameObject == null || !d.gameObject.activeInHierarchy) continue;
                            string nm = d.gameObject.name;
                            if (nm.ToLowerInvariant().IndexOf(df) < 0) continue;
                            matched++;
                            try
                            {
                                FieldInfo hf = typeof(Game.Destructible).GetField("m_health", AllFlags);
                                Game.Health h = !ReferenceEquals(hf, null) ? hf.GetValue(d) as Game.Health : null;
                                if (h == null) h = d.gameObject.GetComponent<Game.Health>();
                                if (h != null)
                                {
                                    for (int k = 0; k < 12 && !h.Dead; k++) h.ApplyDamageDirectly(999999f);
                                    if (h.Dead) destroyed++;
                                }
                                else
                                {
                                    MethodInfo hd = typeof(Game.Destructible).GetMethod("HandleDestroyed", AllFlags);
                                    if (!ReferenceEquals(hd, null)) { hd.Invoke(d, null); destroyed++; }
                                }
                            }
                            catch { }
                        }
                    }
                    return "{\"ok\":true,\"matched\":" + matched.ToString(CultureInfo.InvariantCulture) + ",\"destroyed\":" + destroyed.ToString(CultureInfo.InvariantCulture) + "}";
                }                case "destructibles":
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"items\":[");
                    bool first = true;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.Destructible));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.Destructible d = o as Game.Destructible;
                            if (d == null || d.gameObject == null) continue;
                            if (!first) sb.Append(",");
                            first = false;
                            string hinfo = "";
                            try
                            {
                                FieldInfo hf = typeof(Game.Destructible).GetField("m_health", AllFlags);
                                Game.Health h = !ReferenceEquals(hf, null) ? hf.GetValue(d) as Game.Health : null;
                                if (h != null) hinfo = ",\"health\":" + Json.Num(h.CurrentHealth) + ",\"dead\":" + Json.Bool(h.Dead);
                            }
                            catch { }
                            sb.Append("{\"name\":" + Json.Str(d.gameObject.name) + ",\"active\":" + Json.Bool(d.gameObject.activeInHierarchy) + ",\"pos\":" + Json.Str(Vec(d.gameObject)) + ",\"state\":" + Json.Str(d.State.ToString()) + hinfo + "}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }
                case "near":
                {
                    if (a.Length < 4) throw new Exception("usage: near <x> <z> <radius>");
                    float nx = float.Parse(a[1], CultureInfo.InvariantCulture);
                    float nz = float.Parse(a[2], CultureInfo.InvariantCulture);
                    float nr = float.Parse(a[3], CultureInfo.InvariantCulture);
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"objects\":[");
                    bool first = true;
                    int shown = 0;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(GameObject));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            GameObject go = o as GameObject;
                            if (go == null || !go.activeInHierarchy) continue;
                            Vector3 p = go.transform.position;
                            float dx = p.x - nx;
                            float dz = p.z - nz;
                            if (dx * dx + dz * dz > nr * nr) continue;
                            if (shown >= 120) break;
                            shown++;
                            if (!first) sb.Append(",");
                            first = false;
                            sb.Append("{\"name\":" + Json.Str(go.name) + ",\"pos\":" + Json.Str(Vec(go)) + ",\"comps\":[");
                            Component[] comps = go.GetComponents<Component>();
                            bool cf = true;
                            int cc = 0;
                            if (comps != null)
                            {
                                foreach (Component c in comps)
                                {
                                    if (c == null) continue;
                                    if (cc++ >= 10) break;
                                    if (!cf) sb.Append(",");
                                    cf = false;
                                    sb.Append(Json.Str(c.GetType().Name));
                                }
                            }
                            sb.Append("]}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "use_transition":
                {
                    string tf = a.Length > 1 ? a[1].ToLowerInvariant() : "";
                    bool doTrigger = a.Length > 2 && a[2].ToLowerInvariant() == "trigger";
                    int triggered = 0;
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"transitions\":[");
                    bool first = true;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(Game.SceneTransition));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            Game.SceneTransition tr = o as Game.SceneTransition;
                            if (tr == null || tr.gameObject == null || !tr.gameObject.activeInHierarchy) continue;
                            string nm = tr.gameObject.name;
                            if (tf.Length > 0 && nm.ToLowerInvariant().IndexOf(tf) < 0) continue;
                            bool valid = false;
                            bool gameValid = false;
                            int wait = -1;
                            string linked = "";
                            string startName = "";
                            try { MethodInfo vt = typeof(Game.SceneTransition).GetMethod("ValidToTransition", AllFlags); if (!ReferenceEquals(vt, null)) valid = (bool)vt.Invoke(tr, null); } catch { }
                            try { MethodInfo ig = typeof(Game.SceneTransition).GetMethod("IsGameStateValidToTransition", AllFlags); if (!ReferenceEquals(ig, null)) gameValid = (bool)ig.Invoke(tr, null); } catch { }
                            try { FieldInfo wl = typeof(Game.SceneTransition).GetField("m_partyWaitList", AllFlags); if (!ReferenceEquals(wl, null)) { System.Collections.ICollection col = wl.GetValue(tr) as System.Collections.ICollection; if (col != null) wait = col.Count; } } catch { }
                            try { FieldInfo ls = typeof(Game.SceneTransition).GetField("LinkedScene", AllFlags); if (!ReferenceEquals(ls, null)) linked = Convert.ToString(ls.GetValue(tr), CultureInfo.InvariantCulture); } catch { }
                            try { FieldInfo sp = typeof(Game.SceneTransition).GetField("StartPointOverride", AllFlags); if (!ReferenceEquals(sp, null)) startName = Convert.ToString(sp.GetValue(tr), CultureInfo.InvariantCulture); } catch { }
                            if (doTrigger && valid && gameValid)
                            {
                                try { MethodInfo ts = typeof(Game.SceneTransition).GetMethod("TriggerSceneTransition", AllFlags); if (!ReferenceEquals(ts, null)) { ts.Invoke(tr, null); triggered++; } } catch { }
                            }
                            if (!first) sb.Append(",");
                            first = false;
                            sb.Append("{\"name\":" + Json.Str(nm) + ",\"pos\":" + Json.Str(Vec(tr.gameObject)) + ",\"valid\":" + Json.Bool(valid) + ",\"gameValid\":" + Json.Bool(gameValid) + ",\"wait\":" + wait.ToString(CultureInfo.InvariantCulture) + ",\"linked\":" + Json.Str(linked) + ",\"start\":" + Json.Str(startName) + "}");
                        }
                    }
                    sb.Append("],\"triggered\":" + triggered.ToString(CultureInfo.InvariantCulture) + "}");
                    return sb.ToString();
                }                case "input_state":
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true");
                    try { sb.Append(",\"timeScale\":" + Fmt(Time.timeScale, "0.00")); } catch { }
                    try { sb.Append(",\"tcPaused\":" + Json.Bool(TimeController.Instance.Paused)); } catch { }
                    try { sb.Append(",\"tcPlayerPaused\":" + Json.Bool(TimeController.Instance.PlayerPaused)); } catch { }
                    try { sb.Append(",\"tcUiPaused\":" + Json.Bool(TimeController.Instance.UiPaused)); } catch { }
                    try { sb.Append(",\"tcSafePaused\":" + Json.Bool(TimeController.Instance.SafePaused)); } catch { }
                    try { sb.Append(",\"disableInput\":" + Json.Bool(GameInput.DisableInput)); } catch { }
                    try { sb.Append(",\"gsPaused\":" + Json.Bool(SDK.GameState.Paused)); } catch { }
                    try { sb.Append(",\"gsInCombat\":" + Json.Bool(SDK.GameState.InCombat)); } catch { }
                    try { sb.Append(",\"cutsceneActive\":" + Json.Bool(SDK.Cutscene.CutsceneActive)); } catch { }
                    try { sb.Append(",\"fadeActive\":" + Json.Bool(Game.FadeManager.Instance.IsFadeActive())); } catch { }
                    try { sb.Append(",\"convRunning\":" + Json.Bool(ConversationManager.Instance.IsConversationOrSIRunning())); } catch { }
                    try { sb.Append(",\"loadingVisible\":" + Json.Bool(UILoadingScreen.IsVisible)); } catch { }
                    try { sb.Append(",\"hasIsControllableMethod\":" + Json.Bool(!ReferenceEquals(typeof(SDK.PartyMemberAI).GetMethod("IsControllable", AllFlags), null))); } catch { }
                    sb.Append("}");
                    return sb.ToString();
                }
                case "set_input":
                {
                    string mode = a.Length > 1 ? a[1].ToLowerInvariant() : "resume";
                    if (mode == "enable" || mode == "resume")
                    {
                        try { GameInput.DisableInput = false; } catch { }
                        try { GameInput.ClickHandled = false; } catch { }
                    }
                    if (mode == "disable")
                    {
                        try { GameInput.DisableInput = true; } catch { }
                    }
                    if (mode == "unpause" || mode == "resume")
                    {
                        try { TimeController.Instance.SetNormal(); } catch { }
                        try { TimeController.Instance.Paused = false; } catch { }
                        try { TimeController.Instance.SafePaused = false; } catch { }
                        try { TimeController.Instance.UiPaused = false; } catch { }
                        try
                        {
                            FieldInfo pp = typeof(TimeController).GetField("m_PlayerPaused", AllFlags);
                            if (!ReferenceEquals(pp, null)) pp.SetValue(TimeController.Instance, false);
                        }
                        catch { }
                        try
                        {
                            FieldInfo ps = typeof(TimeController).GetField("m_sourcesPaused", AllFlags);
                            if (!ReferenceEquals(ps, null))
                            {
                                System.Collections.IList list = ps.GetValue(TimeController.Instance) as System.Collections.IList;
                                if (list != null) list.Clear();
                            }
                        }
                        catch { }
                    }
                    return "{\"ok\":true,\"mode\":" + Json.Str(mode) + "}";
                }                case "gear":
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"party\":[");
                    bool first = true;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        if (!first) sb.Append(",");
                        first = false;
                        Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                        Game.Equipment eq = pm.gameObject.GetComponent<Game.Equipment>();
                        sb.Append("{\"name\":" + Json.Str(CharName(st)));
                        sb.Append(",\"equipped\":[");
                        bool ef = true;
                        if (!ReferenceEquals(eq, null))
                        {
                            string[] fnames = new string[] { "m_primaryWeapon", "m_secondaryWeapon", "m_armor", "m_chestArmor", "m_headArmor", "m_helmet", "m_handsArmor", "m_gloves", "m_feetArmor", "m_boots" };
                            foreach (string fn in fnames)
                            {
                                try
                                {
                                    FieldInfo fi = typeof(Game.Equipment).GetField(fn, AllFlags);
                                    if (ReferenceEquals(fi, null)) continue;
                                    Game.Equippable e = fi.GetValue(eq) as Game.Equippable;
                                    if (e == null) continue;
                                    string nm = "";
                                    try { Item it = e.GetComponent<Item>(); if (it != null) nm = SafeStr(it.Name); } catch { }
                                    if (string.IsNullOrEmpty(nm)) { try { nm = e.gameObject.name; } catch { } }
                                    string dmg = "";
                                    try
                                    {
                                        PropertyInfo ap = typeof(Game.Equippable).GetProperty("Attack", AllFlags);
                                        object ab = !ReferenceEquals(ap, null) ? ap.GetValue(e, null) : null;
                                        if (ab != null)
                                        {
                                            FieldInfo ddf = ab.GetType().GetField("DamageData", AllFlags);
                                            object dd = !ReferenceEquals(ddf, null) ? ddf.GetValue(ab) : null;
                                            if (dd != null)
                                            {
                                                FieldInfo mnf = dd.GetType().GetField("Minimum", AllFlags);
                                                FieldInfo mxf = dd.GetType().GetField("Maximum", AllFlags);
                                                FieldInfo tyf = dd.GetType().GetField("Type", AllFlags);
                                                float mn = !ReferenceEquals(mnf, null) ? Convert.ToSingle(mnf.GetValue(dd), CultureInfo.InvariantCulture) : 0f;
                                                float mx = !ReferenceEquals(mxf, null) ? Convert.ToSingle(mxf.GetValue(dd), CultureInfo.InvariantCulture) : 0f;
                                                string ty = !ReferenceEquals(tyf, null) ? Convert.ToString(tyf.GetValue(dd), CultureInfo.InvariantCulture) : "";
                                                dmg = ",\"dmg\":\"" + Fmt(mn, "0.#") + "-" + Fmt(mx, "0.#") + " " + ty + "\"";
                                            }
                                        }
                                    }
                                    catch { }
                                    if (!ef) sb.Append(",");
                                    ef = false;
                                    sb.Append("{\"slot\":" + Json.Str(fn) + ",\"item\":" + Json.Str(nm) + dmg + "}");
                                }
                                catch { }
                            }
                        }
                        sb.Append("],\"inventory\":[");
                        bool inf = true;
                        try
                        {
                            System.Collections.IEnumerable items = pm.Inventory;
                            if (items != null)
                            {
                                int cnt = 0;
                                foreach (object o in items)
                                {
                                    if (o == null) continue;
                                    Item it = o as Item;
                                    if (it == null)
                                    {
                                        try { FieldInfo bif = o.GetType().GetField("baseItem", AllFlags); if (!ReferenceEquals(bif, null)) it = bif.GetValue(o) as Item; } catch { }
                                    }
                                    if (it == null) continue;
                                    if (cnt++ >= 40) break;
                                    string nm = "";
                                    try { nm = SafeStr(it.Name); } catch { }
                                    if (!inf) sb.Append(",");
                                    inf = false;
                                    sb.Append(Json.Str(nm));
                                }
                            }
                        }
                        catch { }
                        sb.Append("]}");
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "give_item":
                {
                    if (a.Length < 3) throw new Exception("usage: give_item <character filter> <prefab path> [quality]");
                    string cf = a[1].ToLowerInvariant();
                    string path = a[2];
                    string q = a.Length > 3 ? a[3] : "";
                    Game.PartyMemberAI target = null;
                    foreach (Game.PartyMemberAI pm in GetPartyMembers())
                    {
                        Game.CharacterStats st = pm.gameObject.GetComponent<Game.CharacterStats>();
                        string nm = CharName(st).ToLowerInvariant();
                        string on = pm.gameObject.name.ToLowerInvariant();
                        if (nm.IndexOf(cf) >= 0 || on.IndexOf(cf) >= 0) { target = pm; break; }
                    }
                    if (target == null) return "{\"ok\":false,\"error\":\"character not found\"}";
                    UnityEngine.Object asset = Game.GameUtilities.Instance.AssetHelper_LoadAsset(path, false);
                    GameObject prefab = asset as GameObject;
                    if (prefab == null) return "{\"ok\":false,\"error\":\"prefab not found\"}";
                    GameObject go = prefab;
                    if (q.Length > 0) go = UnityEngine.Object.Instantiate(prefab) as GameObject;
                    Item item = go.GetComponent<Item>();
                    if (item == null) return "{\"ok\":false,\"error\":\"no Item component\"}";
                    if (q.Length > 0)
                    {
                        try
                        {
                            Type enumType = typeof(ItemQualityScalingLookup).GetNestedType("ItemQualityScale", AllFlags);
                            object qv = Enum.Parse(enumType, q, true);
                            MonoBehaviour[] mbs = go.GetComponents<MonoBehaviour>();
                            foreach (MonoBehaviour mb in mbs)
                            {
                                if (mb == null) continue;
                                MethodInfo setq = mb.GetType().GetMethod("SetQualityScaleLevel", AllFlags);
                                if (!ReferenceEquals(setq, null)) { setq.Invoke(mb, new object[] { qv }); break; }
                            }
                        }
                        catch { }
                    }
                    int added = 0;
                    try { added = target.Inventory.AddItem(item, 1); } catch { try { added = target.Inventory.AddItem(item, 1, 0); } catch { } }
                    bool equipped = false;
                    try
                    {
                        Game.Equippable eqp = go.GetComponent<Game.Equippable>();
                        Game.Equipment eq = target.gameObject.GetComponent<Game.Equipment>();
                        string slotName = a.Length > 4 ? a[4] : "";
                        if (eqp != null && eq != null)
                        {
                            if (slotName.Length > 0)
                            {
                                object slotVal = Enum.Parse(typeof(Game.Equippable.EquipmentSlot), slotName, true);
                                eq.Equip(eqp, (Game.Equippable.EquipmentSlot)slotVal, false);
                            }
                            else
                            {
                                eq.Equip(eqp);
                            }
                            equipped = true;
                        }
                    }
                    catch { }
                    string nm2 = "";
                    try { nm2 = SafeStr(item.Name); } catch { }
                    return "{\"ok\":true,\"item\":" + Json.Str(nm2) + ",\"added\":" + added.ToString(CultureInfo.InvariantCulture) + ",\"equipped\":" + Json.Bool(equipped) + "}";
                }                case "give_quest":
                {
                    if (a.Length < 2) throw new Exception("usage: give_quest <itemName> [count]");
                    int cnt = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : 1;
                    Scripts.GiveItem(a[1], cnt);
                    return "{\"ok\":true,\"item\":" + Json.Str(a[1]) + ",\"count\":" + cnt.ToString(CultureInfo.InvariantCulture) + "}";
                }
                case "take_quest":
                {
                    if (a.Length < 2) throw new Exception("usage: take_quest <itemName> [count]");
                    int cnt = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : 1;
                    Scripts.RemoveItemStack(a[1], cnt);
                    return "{\"ok\":true,\"item\":" + Json.Str(a[1]) + ",\"count\":" + cnt.ToString(CultureInfo.InvariantCulture) + "}";
                }                case "give_inv":
                {
                    if (a.Length < 2) throw new Exception("usage: give_inv <prefab path> [count] [quality]");
                    string path = a[1];
                    int cnt = a.Length > 2 ? int.Parse(a[2], CultureInfo.InvariantCulture) : 1;
                    string q = a.Length > 3 ? a[3] : "";
                    UnityEngine.Object asset = Game.GameUtilities.Instance.AssetHelper_LoadAsset(path, false);
                    GameObject prefab = asset as GameObject;
                    if (prefab == null) return "{\"ok\":false,\"error\":\"prefab not found\"}";
                    GameObject go = prefab;
                    if (q.Length > 0) go = UnityEngine.Object.Instantiate(prefab) as GameObject;
                    Item item = go.GetComponent<Item>();
                    if (item == null) return "{\"ok\":false,\"error\":\"no Item component\"}";
                    if (q.Length > 0)
                    {
                        try
                        {
                            Type enumType = typeof(ItemQualityScalingLookup).GetNestedType("ItemQualityScale", AllFlags);
                            object qv = Enum.Parse(enumType, q, true);
                            MonoBehaviour[] mbs = go.GetComponents<MonoBehaviour>();
                            foreach (MonoBehaviour mb in mbs)
                            {
                                if (mb == null) continue;
                                MethodInfo setq = mb.GetType().GetMethod("SetQualityScaleLevel", AllFlags);
                                if (!ReferenceEquals(setq, null)) { setq.Invoke(mb, new object[] { qv }); break; }
                            }
                        }
                        catch { }
                    }
                    int added = 0;
                    int added2 = -99;
                    string err = "";
                    bool piFound = false;
                    try
                    {
                        Game.PlayerInventory pi = Game.GameState.s_playerCharacter.GetComponent<Game.PlayerInventory>();
                        if (pi == null) pi = UnityEngine.Object.FindObjectOfType(typeof(Game.PlayerInventory)) as Game.PlayerInventory;
                        if (pi != null)
                        {
                            piFound = true;
                            added = pi.AddItemAndLog(item, cnt, null);
                            try { added2 = pi.AddItem(item, cnt); } catch (Exception ex2) { err = ex2.Message; }
                        }
                    }
                    catch (Exception ex) { err = ex.ToString(); }
                    string nm2 = "";
                    try { nm2 = SafeStr(item.Name); } catch { }
                    return "{\"ok\":true,\"item\":" + Json.Str(nm2) + ",\"added\":" + added.ToString(CultureInfo.InvariantCulture) + ",\"added2\":" + added2.ToString(CultureInfo.InvariantCulture) + ",\"piFound\":" + Json.Bool(piFound) + ",\"err\":" + Json.Str(err) + "}";
                }
                case "player_inv":
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"items\":[");
                    bool first = true;
                    try
                    {
                        Game.PlayerInventory pi = Game.GameState.s_playerCharacter.GetComponent<Game.PlayerInventory>();
                        if (pi != null)
                        {
                            int cnt = 0;
                            foreach (object o in pi)
                            {
                                if (o == null) continue;
                                Item it = o as Item;
                                if (it == null)
                                {
                                    try { FieldInfo bif = o.GetType().GetField("baseItem", AllFlags); if (!ReferenceEquals(bif, null)) it = bif.GetValue(o) as Item; } catch { }
                                }
                                if (it == null) continue;
                                if (cnt++ >= 120) break;
                                string nm = "";
                                try { nm = SafeStr(it.Name); } catch { }
                                if (!first) sb.Append(",");
                                first = false;
                                sb.Append(Json.Str(nm));
                            }
                        }
                    }
                    catch { }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "children":
                {
                    if (a.Length < 2) throw new Exception("usage: children <name filter>");
                    string cf2 = a[1].ToLowerInvariant();
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"objects\":[");
                    bool first = true;
                    int shown = 0;
                    UnityEngine.Object[] objs = Resources.FindObjectsOfTypeAll(typeof(GameObject));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            GameObject go = o as GameObject;
                            if (go == null) continue;
                            try { if (!go.scene.IsValid()) continue; } catch { }
                            string nm = go.name;
                            if (nm.ToLowerInvariant().IndexOf(cf2) < 0) continue;
                            if (shown++ >= 80) break;
                            if (!first) sb.Append(",");
                            first = false;
                            string parent = "";
                            try { parent = go.transform.parent != null ? go.transform.parent.name : ""; } catch { }
                            sb.Append("{\"name\":" + Json.Str(nm) + ",\"pos\":" + Json.Str(Vec(go)) + ",\"activeSelf\":" + Json.Bool(go.activeSelf) + ",\"activeInHierarchy\":" + Json.Bool(go.activeInHierarchy) + ",\"parent\":" + Json.Str(parent) + ",\"comps\":[");
                            Component[] comps = go.GetComponents<Component>();
                            bool cfirst = true;
                            int cc = 0;
                            if (comps != null)
                            {
                                foreach (Component c in comps)
                                {
                                    if (c == null) continue;
                                    if (cc++ >= 16) break;
                                    if (!cfirst) sb.Append(",");
                                    cfirst = false;
                                    sb.Append(Json.Str(c.GetType().Name));
                                }
                            }
                            sb.Append("]}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }
                case "object_scripts":
                {
                    if (a.Length < 2) throw new Exception("usage: object_scripts <name filter>");
                    string of = a[1].ToLowerInvariant();
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"objects\":[");
                    bool firstObj = true;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(GameObject));
                    int shown = 0;
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            GameObject go = o as GameObject;
                            if (go == null || !go.activeInHierarchy) continue;
                            if (go.name.ToLowerInvariant().IndexOf(of) < 0) continue;
                            ScriptEvent se = go.GetComponent<ScriptEvent>();
                            if (se == null) continue;
                            if (shown++ >= 20) break;
                            if (!firstObj) sb.Append(",");
                            firstObj = false;
                            sb.Append("{\"name\":" + Json.Str(go.name) + ",\"pos\":" + Json.Str(Vec(go)) + ",\"scripts\":[");
                            bool firstScript = true;
                            if (se.Scripts != null)
                            {
                                foreach (ActionScript asc in se.Scripts)
                                {
                                    if (asc == null) continue;
                                    if (!firstScript) sb.Append(",");
                                    firstScript = false;
                                    sb.Append("{\"event\":" + Json.Str(asc.eventType.ToString()) + ",\"conds\":[");
                                    bool firstCond = true;
                                    if (asc.Conditionals != null)
                                    {
                                        foreach (object cond in asc.Conditionals)
                                        {
                                            if (cond == null) continue;
                                            if (!firstCond) sb.Append(",");
                                            firstCond = false;
                                            string cf = "";
                                            string cp = "";
                                            try { FieldInfo ff = cond.GetType().GetField("Function", AllFlags); if (!ReferenceEquals(ff, null)) cf = Convert.ToString(ff.GetValue(cond), CultureInfo.InvariantCulture); } catch { }
                                            try
                                            {
                                                FieldInfo pf = cond.GetType().GetField("Parameters", AllFlags);
                                                System.Collections.IEnumerable pars = !ReferenceEquals(pf, null) ? pf.GetValue(cond) as System.Collections.IEnumerable : null;
                                                if (pars != null)
                                                {
                                                    List<string> pl = new List<string>();
                                                    foreach (object pv in pars) pl.Add(pv != null ? Convert.ToString(pv, CultureInfo.InvariantCulture) : "");
                                                    cp = string.Join(" | ", pl.ToArray());
                                                }
                                            }
                                            catch { }
                                            sb.Append("{\"fn\":" + Json.Str(cf) + ",\"params\":" + Json.Str(cp) + "}");
                                        }
                                    }
                                    sb.Append("],\"calls\":[");
                                    bool firstCall = true;
                                    if (asc.ScriptCalls != null)
                                    {
                                        int limit = 0;
                                        foreach (object sc in asc.ScriptCalls)
                                        {
                                            if (sc == null) continue;
                                            if (limit++ >= 20) break;
                                            if (!firstCall) sb.Append(",");
                                            firstCall = false;
                                            string fn = "";
                                            string par = "";
                                            try
                                            {
                                                object dataObj = sc;
                                                PropertyInfo dp = sc.GetType().GetProperty("Data", AllFlags);
                                                if (!ReferenceEquals(dp, null)) dataObj = dp.GetValue(sc, null);
                                                if (!ReferenceEquals(dataObj, null))
                                                {
                                                    PropertyInfo fnp = dataObj.GetType().GetProperty("FullName", AllFlags);
                                                    if (!ReferenceEquals(fnp, null)) fn = SafeStr(Convert.ToString(fnp.GetValue(dataObj, null), CultureInfo.InvariantCulture));
                                                    PropertyInfo pp = dataObj.GetType().GetProperty("Parameters", AllFlags);
                                                    System.Collections.IEnumerable pars = !ReferenceEquals(pp, null) ? pp.GetValue(dataObj, null) as System.Collections.IEnumerable : null;
                                                    if (pars != null)
                                                    {
                                                        List<string> pl = new List<string>();
                                                        foreach (object pv in pars) pl.Add(pv != null ? Convert.ToString(pv, CultureInfo.InvariantCulture) : "");
                                                        par = string.Join(" | ", pl.ToArray());
                                                    }
                                                }
                                            }
                                            catch { }
                                            sb.Append("{\"fn\":" + Json.Str(fn) + ",\"params\":" + Json.Str(par) + "}");
                                        }
                                    }
                                    sb.Append("]}");
                                }
                            }
                            sb.Append("]}");
                        }
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }
                case "run_script":
                {
                    if (a.Length < 3) throw new Exception("usage: run_script <name filter> <eventName>");
                    string rf = a[1].ToLowerInvariant();
                    string evName = a[2];
                    int ran = 0;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(GameObject));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            GameObject go = o as GameObject;
                            if (go == null || !go.activeInHierarchy) continue;
                            if (go.name.ToLowerInvariant().IndexOf(rf) < 0) continue;
                            ScriptEvent se = go.GetComponent<ScriptEvent>();
                            if (se == null) continue;
                            try
                            {
                                object ev = Enum.Parse(typeof(ScriptEvent.ScriptEvents), evName, true);
                                se.ExecuteScript((ScriptEvent.ScriptEvents)ev);
                                ran++;
                            }
                            catch { }
                        }
                    }
                    return "{\"ok\":true,\"ran\":" + ran.ToString(CultureInfo.InvariantCulture) + "}";
                }                case "run_script_one":
                {
                    if (a.Length < 3) throw new Exception("usage: run_script_one <exact name> <eventName>");
                    string rf = a[1].ToLowerInvariant();
                    string evName = a[2];
                    int ran = 0;
                    UnityEngine.Object[] objs = UnityEngine.Object.FindObjectsOfType(typeof(GameObject));
                    if (objs != null)
                    {
                        foreach (UnityEngine.Object o in objs)
                        {
                            GameObject go = o as GameObject;
                            if (go == null || !go.activeInHierarchy) continue;
                            if (go.name.ToLowerInvariant() != rf) continue;
                            ScriptEvent se = go.GetComponent<ScriptEvent>();
                            if (se == null) continue;
                            try
                            {
                                object ev = Enum.Parse(typeof(ScriptEvent.ScriptEvents), evName, true);
                                se.ExecuteScript((ScriptEvent.ScriptEvents)ev);
                                ran++;
                            }
                            catch { }
                        }
                    }
                    return "{\"ok\":true,\"ran\":" + ran.ToString(CultureInfo.InvariantCulture) + "}";
                }
                case "set_global":
                {
                    if (a.Length < 3) throw new Exception("usage: set_global <name> <intValue>");
                    int gv = int.Parse(a[2], CultureInfo.InvariantCulture);
                    Scripts.SetGlobalValue(a[1], gv);
                    return "{\"ok\":true,\"name\":" + Json.Str(a[1]) + ",\"value\":" + gv.ToString(CultureInfo.InvariantCulture) + "}";
                }                case "quest_event":
                {
                    if (a.Length < 3) throw new Exception("usage: quest_event <questKey> <eventId> [0|1]");
                    int qid = int.Parse(a[2], CultureInfo.InvariantCulture);
                    bool qstate = a.Length > 3 ? (a[3] == "1" || a[3].ToLowerInvariant() == "true") : true;
                    SDK.QuestManager qm = SDK.QuestManager.Instance;
                    if (qm == null) return "{\"ok\":false,\"error\":\"no quest manager\"}";
                    qm.SetEventTriggeredState(a[1], qid, qstate);
                    return "{\"ok\":true,\"quest\":" + Json.Str(a[1]) + ",\"event\":" + qid.ToString(CultureInfo.InvariantCulture) + ",\"state\":" + Json.Bool(qstate) + "}";
                }                case "quest_event_name":
                {
                    if (a.Length < 3) throw new Exception("usage: quest_event_name <quest substring> <eventId> [0|1]");
                    string qf = a[1].ToLowerInvariant();
                    int qid = int.Parse(a[2], CultureInfo.InvariantCulture);
                    bool qstate = a.Length > 3 ? (a[3] == "1" || a[3].ToLowerInvariant() == "true") : true;
                    SDK.QuestManager qm = SDK.QuestManager.Instance;
                    if (qm == null) return "{\"ok\":false,\"error\":\"no quest manager\"}";
                    int hits = 0;
                    PropertyInfo lq = typeof(SDK.QuestManager).GetProperty("LoadedQuests", AllFlags);
                    System.Collections.IDictionary dict = !ReferenceEquals(lq, null) ? lq.GetValue(qm, null) as System.Collections.IDictionary : null;
                    if (dict != null)
                    {
                        List<object> keys = new List<object>();
                        foreach (object k in dict.Keys) keys.Add(k);
                        foreach (object k in keys)
                        {
                            string key = Convert.ToString(k, CultureInfo.InvariantCulture);
                            if (key.ToLowerInvariant().IndexOf(qf) < 0) continue;
                            try
                            {
                                Quest qq = dict[k] as Quest;
                                if (qq != null && qstate) qm.SetEventTriggered(qq, qid);
                                else qm.SetEventTriggeredState(key, qid, qstate);
                                hits++;
                            }
                            catch { }
                        }
                    }
                    return "{\"ok\":true,\"hits\":" + hits.ToString(CultureInfo.InvariantCulture) + "}";
                }
                case "quest_debug":
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("{\"ok\":true,\"active\":[");
                    bool first = true;
                    try
                    {
                        SDK.QuestManager qm = SDK.QuestManager.Instance;
                        List<Quest> list = qm.GetActiveQuestList();
                        if (list != null)
                        {
                            foreach (Quest q in list)
                            {
                                if (q == null) continue;
                                if (!first) sb.Append(",");
                                first = false;
                                string info = "";
                                try { info = SafeStr(q.StringTableName); } catch { }
                                sb.Append(Json.Str(info));
                            }
                        }
                    }
                    catch { }
                    sb.Append("]}");
                    return sb.ToString();
                }                case "reflect":
                {
                    if (a.Length < 2) throw new Exception("usage: reflect <type> [filter]");
                    return ReflectCmd(a[1], a.Length > 2 ? a[2] : "");
                }
                default:
                    return "{\"ok\":false,\"error\":" + Json.Str("unknown command: " + op) + "}";
            }
        }
    }

    public static class Json
    {
        public static string Str(string s)
        {
            if (s == null) return "null";
            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u" + ((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static string Bool(bool b) { return b ? "true" : "false"; }

        public static string Num(float f)
        {
            if (float.IsNaN(f) || float.IsInfinity(f)) return "0";
            return f.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
