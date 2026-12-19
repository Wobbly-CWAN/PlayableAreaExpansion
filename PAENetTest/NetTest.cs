// PAENetTest: Playable Area Expansion's checks between two machines, on the testing kit's network mode (SelfTestPlugin.Net).
// Test only, never released. Cases PA-01..PA-07, PA-10..PA-14 and the run preamble PRE-1..3 of
// scratch/toolkit-work/net-test-plan.md. The mod is reached by name (reflection), so the plugin also loads and runs where
// the mod is absent (a client or a host without it).
//
// One plugin serves every pairing. It looks at who has what:
//   host has PAE, client runs this test and has PAE   pairing A: PA-01..PA-07 (PA-14 is the same with a toolkit 0.4.4 side)
//   host has PAE, client runs this test, no PAE       pairing B: PA-10
//   host has PAE, client doesn't run this test        pairing C: PA-11 (host side; the client's NetPartner observer logs the rest)
//   host has no PAE, client has it                    pairing D: PA-12
//   host without the test (vanilla)                   pairing E: the client runs ClientCases: PA-13
// [PAENet] Only = PA-01,PA-02 runs just those cases (on the driver's cfg).
//
// Check names: "<case> <machine>: <what is expected>", the observed value in the detail. S-PAE1 is PA-04: it FAILs today.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using IngameDebugConsole;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PAENetTest
{
    [BepInPlugin("cwan.playableareaexpansion.nettest", "PAE NetTest", "0.0.1")]
    [BepInDependency(ModdingToolkitPlugin.PluginGuid, MyPluginInfo.TOOLKIT_MIN)]
    // Soft: a machine without the mod still runs the test (pairings B and E), and a mod that failed to load shows as a FAIL.
    [BepInDependency("cwan.playableareaexpansion", BepInDependency.DependencyFlags.SoftDependency)]
    [ModNetwork(NetworkSide.Everyone)]
    public class PaeNetTest : SelfTestPlugin
    {
        private const string PaeGuid = "cwan.playableareaexpansion";
        private static readonly string[] FourGuids = { "cwan.cheatsmenu", "cwan.multiplehouses", PaeGuid, "cwan.easybuttons" };

        private readonly ConfigEntry<string> _only;
        private readonly ConfigEntry<bool> _space;
        private static LogCapture _log;

        protected override bool AutoPatch => false;
        protected override float SectionLimit => 600f;
        protected override float NetCaseLimit => 3000f;
        protected override string NetName => "PAE";

        public PaeNetTest()
        {
            _space = BindConfig("PAENet", "Space", false, "Also run PA-06, the Space round trip. Off by default: enable it only on the last test of a session, since a failed trip back leaves the session in Space.");
            _only = BindConfig("PAENet", "Only", "", "Run only these cases, comma-separated (PA-01,PA-02); empty runs every case of the pairing.");
            // The runner reads BepInEx's header in this cfg, which BepInEx writes only when a bind adds a key: save it when the runner's cfg already holds every key.
            Config.Save();
        }

        protected override string SkipSection(string what)
        {
            var want = (_only.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            if (want.Count == 0 || !what.StartsWith("PA-")) return null;
            return want.Any(w => what.StartsWith(w, StringComparison.OrdinalIgnoreCase)) ? null : "not in [PAENet] Only";
        }

        // ================================================================== the mod, by name

        private static object Pae => PluginInstance(PaeGuid);
        private static bool HasPae => Pae != null;
        private static object Fld(string name) { var p = Pae; return p == null ? null : AccessTools.Field(p.GetType(), name)?.GetValue(p); }
        private static WorldConfigFile PaeWorld => Fld("_world") as WorldConfigFile;
        private static WorldSetting<bool> Raise => Fld("_raise") as WorldSetting<bool>;
        private static WorldSetting<bool> Push => Fld("_push") as WorldSetting<bool>;
        private static WorldSetting<int> Height => Fld("_height") as WorldSetting<int>;
        private static WorldSetting<int> Distance => Fld("_distance") as WorldSetting<int>;

        // The mod's own (managed) types, from its assembly: no scan of every assembly.
        private static Type PaeType(string name) => Pae?.GetType().Assembly.GetType(name);

        private static float? BorderStatic(string prop)
        {
            var t = PaeType("PlayableAreaExpansion.Border");
            var p = t == null ? null : AccessTools.Property(t, prop);
            return p == null ? (float?)null : (float)p.GetValue(null, null);
        }

        private static bool PastTheGridActive()
        {
            var t = PaeType("PlayableAreaExpansion.PastTheGrid");
            var f = t == null ? null : AccessTools.Field(t, "Active");
            return f != null && (bool)f.GetValue(null);
        }

        // ---- the border as the scene has it (works with or without the mod): the same measure the mod uses
        private static Scene IslandScene() { var sc = SceneManager.GetSceneByName("WobblyIsland"); return sc.IsValid() && sc.isLoaded ? sc : default; }

        private static GameObject Bounds()
        {
            var sc = IslandScene();   // not loaded while the session is in Space
            return sc.IsValid() ? sc.GetRootGameObjects().FirstOrDefault(r => r.name == "WorldBounds") : null;
        }

        private static float WMin(BoxCollider b, int axis) => b.transform.position[axis] + (b.center[axis] - b.size[axis] / 2f) * b.transform.lossyScale[axis];

        private static bool Border(out float ceiling, out float wall)
        {
            ceiling = wall = float.NaN;
            var root = Bounds();
            var top = root ? root.transform.Find("Top")?.GetComponent<BoxCollider>() : null;
            var right = root ? root.transform.Find("Right")?.GetComponent<BoxCollider>() : null;
            if (!top || !right) return false;
            ceiling = WMin(top, 1);
            wall = WMin(right, 0);
            return true;
        }

        private static string BorderText() => Border(out var c, out var w) ? $"ceiling {c:F0}, walls {w:F0}" : "no WorldBounds";
        private static bool BorderIs(float ceiling, float wall, float tol = 1f) => Border(out var c, out var w) && Mathf.Abs(c - ceiling) <= tol && Mathf.Abs(w - wall) <= tol;
        private static bool IsVanilla() => BorderIs(495f, 1495f);

        private static bool Seabed() { var sc = IslandScene(); return sc.IsValid() && sc.GetRootGameObjects().Any(r => r.name == "PlayableAreaExpansion_Seabed"); }

        private static string Fx(float v) => v.ToString("R", CultureInfo.InvariantCulture);
        private static float Px(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        // ---- log lines (the capture opens before the session, so island-load lines are in it)
        private static bool Seen(string text) => _log != null && _log.Lines.Any(l => l.IndexOf(text, StringComparison.Ordinal) >= 0 && l.IndexOf("[selftest]", StringComparison.Ordinal) < 0);
        private static int Count(string text) => _log == null ? 0 : _log.Lines.Count(l => l.IndexOf(text, StringComparison.Ordinal) >= 0 && l.IndexOf("[selftest]", StringComparison.Ordinal) < 0);
        private static int IndexOfLine(string text) => _log == null ? -1 : _log.Lines.FindIndex(l => l.IndexOf(text, StringComparison.Ordinal) >= 0 && l.IndexOf("[selftest]", StringComparison.Ordinal) < 0);

        protected override void BeforeWorld()
        {
            if (_log == null) _log = new LogCapture();
            Info($"PAE net test: role {NetRole.Value}, PAE here {(HasPae ? "yes" : "no")}, toolkit {PluginVersion(ModdingToolkitPlugin.PluginGuid)}");
        }

        protected override IEnumerator WorldChecks() { yield break; }

        // ================================================================== run preamble (once per session, whichever test runs first)

        private const string PreFlag = "cwan.nettest.preamble";
        private static bool PreDone => AppDomain.CurrentDomain.GetData(PreFlag) != null;
        private static void PreMark() => AppDomain.CurrentDomain.SetData(PreFlag, "done");

        private static List<string> LoadedToolkitMods() =>
            FourGuids.Where(g => PluginInstance(g) is ToolkitMod).ToList();

        private static string Ids() => string.Join(",", Net.Players.Select(p => p.NetworkId).OrderBy(x => x));

        /// <summary>Host side: PRE-1 (host's view of the client), then the client's side by a step.</summary>
        private IEnumerator HostPreamble()
        {
            if (PreDone || !HasPartner) yield break;
            PreMark();
            string view = "";
            var players = ClientPlayers.Where(p => p != null).ToList();
            if (players.Count == 0) players = Net.Players.Where(p => !p.IsLocal).ToList();
            bool peers = players.Count > 0 && players.All(p => p.Peer != null);
            Check("PRE-1 host: every client player has a toolkit peer", peers, $"{players.Count} client player(s): {string.Join(", ", players.Select(p => p + " peer " + (p.Peer != null)))}");
            if (peers) view = string.Join(",", FourGuids.Where(g => players[0].HasMod(g)));
            bool same = peers && players.All(p => FourGuids.All(g => p.HasMod(g) == players[0].HasMod(g)));
            Check("PRE-1 host: split-screen players of one client report the same mod set", same, peers ? string.Join(" | ", players.Select(p => string.Join(",", FourGuids.Where(g => p.HasMod(g))))) : "no peers");
            string vals = HasPae && Raise != null ? string.Join(",", Raise.Value, Height.Value, Push.Value, Distance.Value) : "none";
            yield return Step("pre", string.Join(";", string.Join(",", LoadedToolkitMods()), view, vals, Ids(), ModWorld.Kind, ModWorld.IsFreeRoam));
        }

        /// <summary>Client side of the preamble. arg: host mods;host's view of this client;values;ids;kind;freeroam.</summary>
        private IEnumerator ClientPre(string arg)
        {
            if (PreDone) yield break;
            PreMark();
            var a = arg.Split(';');
            var hostMods = a[0].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            var hostView = a[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            var mine = LoadedToolkitMods();
            yield return Until(() => Net.HostToolkit != PeerState.Unknown, 20f);
            Check("PRE-1 client: the host's toolkit is present", Net.HostToolkit == PeerState.Present, Net.HostToolkit.ToString());
            var seen = FourGuids.Where(g => Net.HostHasMod(g)).ToList();
            Check("PRE-1 client: HostHasMod is true exactly for the host's ToolkitMods", seen.OrderBy(x => x).SequenceEqual(hostMods.OrderBy(x => x)), $"client sees [{string.Join(",", seen)}], host has [{string.Join(",", hostMods)}]");
            Check("PRE-1 client: the host's peer list for this client equals the mods loaded here", hostView.OrderBy(x => x).SequenceEqual(mine.OrderBy(x => x)), $"host sees [{string.Join(",", hostView)}], here [{string.Join(",", mine)}]");
            if (HasPae)
            {
                var w = PaeWorld;
                yield return Until(() => w != null && w.IsLoaded, 20f);
                string vals = Raise != null ? string.Join(",", Raise.Value, Height.Value, Push.Value, Distance.Value) : "none";
                bool hostPae = hostMods.Contains(PaeGuid);
                if (hostPae) Check("PRE-2 client: this world's PAE values equal the host's", vals == a[2], $"client {vals}, host {a[2]}");
                else Check("PRE-2 client: a host with the toolkit but not PAE gives loaded defaults", w != null && w.IsLoaded && vals == "False,1500,False,3000", $"IsLoaded {w?.IsLoaded}, values {vals}");
                Check("PRE-2 client: the world values can't be edited here", w != null && !w.CanEdit, $"CanEdit {w?.CanEdit}");
            }
            else Skip("PRE-2 client: this world's PAE values equal the host's", "PAE isn't loaded on this machine");
            Check("PRE-3 client: the world is the island, in free roam", ModWorld.Kind == WorldKind.Island && ModWorld.IsFreeRoam, $"{ModWorld.Kind}, free roam {ModWorld.IsFreeRoam}");
            Check("PRE-3 client: both machines list the same player ids", Ids() == a[3], $"client {Ids()}, host {a[3]}");
        }

        // ================================================================== host

        protected override IEnumerator HostBeforeJoin()
        {
            if (!HasPae) yield break;
            // PA-01 setup: the host's border is grown before the client joins.
            var w = PaeWorld;
            yield return Until(() => w != null && w.IsLoaded, 60f);
            Check("PA-01 host: this world's settings are loaded before the client joins", w != null && w.IsLoaded);
            if (w == null || !w.IsLoaded) yield break;
            Raise.Value = true; Height.Value = 2000; Push.Value = true; Distance.Value = 4000;
            var o = new Outcome();
            yield return Until(() => BorderIs(2000f, 4000f), 10f, o);
            Check("PA-01 host: raising to 2000 and pushing out to 4000 grows the border", o.Ok, BorderText());
        }

        protected override IEnumerator HostCases()
        {
            bool partner = HasPartner;
            bool clientHasPae = partner && PartnerPeer != null && PartnerPeer.HasMod(PaeGuid);
            Info($"PAE net test scenario: host PAE {HasPae}, client runs this test {partner}, client PAE {clientHasPae}");
            yield return Guard("PRE", HostPreamble(), 120f);
            if (HasPae && partner && clientHasPae) yield return Guard("pairing A", PairingA(), 2400f);
            else if (HasPae && partner) yield return Guard("PA-10", Pa10(), 400f);
            else if (HasPae) yield return Guard("PA-11", Pa11(), 200f);
            else if (partner) yield return Guard("PA-12", Pa12(), 120f);
            else Info("this host has neither PAE nor a partner running the test: nothing to check here");
        }

        // ------------------------------------------------------------------ pairing A

        private string Values() => string.Join(",", Raise.Value, Height.Value, Push.Value, Distance.Value);

        private IEnumerator PairingA()
        {
            yield return Guard("PA-01", Pa01(), 200f);
            yield return Guard("PA-02", Pa02(), 100f);
            yield return Guard("PA-03", Pa03(), 100f);
            yield return Guard("PA-04", Pa04(), 500f);
            yield return Guard("PA-05", PastTheGrid("PA-05", true), 300f);
            yield return Guard("PA-07", Pa07(), 100f);
            yield return Guard("PA-06", Pa06(), 900f);
            yield return Guard("PA-06 back on the island", EnsureIsland(), 900f);
        }

        private IEnumerator Pa01()
        {
            Check("PA-01 host: the border is still grown to 2000/4000 when the client is in", BorderIs(2000f, 4000f), BorderText());
            yield return Step("pa01", Values(), 90f);
        }

        private IEnumerator Pa02()
        {
            Distance.Value = 6000;
            yield return Wait(0.2f);
            Check("PA-02 host: setting the distance to 6000 grows the host's border at once", BorderIs(2000f, 6000f), BorderText());
            yield return Step("pa02", "6000", 30f);
        }

        private IEnumerator Pa03()
        {
            Distance.Value = 3000;
            yield return Wait(1.5f);
            Check("PA-03 host: a smaller distance (3000) leaves the border at 6000", BorderIs(2000f, 6000f), BorderText());
            Check("PA-03 host: the log says the settings want a smaller area", Seen("This world's settings want a smaller area (ceiling 2000, walls 3000)"), "searched the host's log");
            yield return Step("pa03", "", 30f);
        }

        private IEnumerator Pa04()
        {
            // S-PAE1: the host's live border is 6000 while the setting is 3000; a client that joins now builds 3000 from the setting.
            Check("PA-04 host: before the rejoin the live border is 6000 with the setting at 3000", BorderIs(2000f, 6000f) && Distance.Value == 3000, $"{BorderText()}, setting {Distance.Value}");
            var rj = new Outcome();
            yield return ClientRejoin(rj, 10f);
            Check("PA-04 host: the client leaves and joins again", rj.Ok, $"{rj.Seconds:F0} s");
            if (!rj.Ok) yield break;
            Border(out var cc, out var ww);
            yield return Step("pa04", string.Join("|", Fx(cc), Fx(ww)), 90f);
        }

        // PA-05 (pairing A) and PA-10 (pairing B): a remote player and an empty boat past the grid.
        private IEnumerator PastTheGrid(string id, bool clientHasPae)
        {
            var remote = (ClientPlayers.FirstOrDefault(p => p != null)) ?? RemotePlayer;
            Check($"{id} host: there is a client player to move", remote != null);
            if (remote == null) yield break;
            // The empty boat: an existing one of the world, set down past the old edge (the game's prefab spawn needs the addressables lookup; moving one needs only the host).
            var veh = FindBoat();
            Check($"{id} host: the world has a vehicle to leave past the grid", veh != null);
            Vector3 boatSpot = new Vector3(1700f, 1.5f, 0f);
            if (veh != null)
            {
                var rb = veh.GetComponent<Rigidbody>();
                if (rb) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.position = boatSpot; }
                veh.transform.position = boatSpot;
                Info($"{id}: '{veh.name}' set down at {boatSpot}");
            }
            var o = new Outcome();
            yield return MoveRemotePlayer(remote, new Vector3(2500f, 1f, 0f), Quaternion.identity, o, 8f, 25f);
            Check($"{id} host: the client's character reaches (2500, sea level, 0)", o.Ok, $"{o.Seconds:F1} s");
            yield return Wait(5f);
            bool boatThere = veh && veh.gameObject.activeInHierarchy;
            Check($"{id} host: after 5 s the empty boat at (1700, 0, 0) still exists (not despawned)", boatThere, veh ? veh.transform.position.ToString() : "destroyed");
            var pos = PosOf(remote);
            bool alive = DeadOf(remote) != true && pos.HasValue && Mathf.Abs(pos.Value.x - 2500f) < 150f && pos.Value.y > -25f;
            Check($"{id} host: after 5 s the client's character is alive and still near x 2500 (above y -25)", alive, $"dead {DeadOf(remote)}, at {pos}");
            // the second move: +50 m, which the client must see
            var o2 = new Outcome();
            yield return MoveRemotePlayer(remote, new Vector3(2550f, 1f, 0f), Quaternion.identity, o2, 8f, 25f);
            Check($"{id} host: moving the client +50 m reaches the client (it sees itself there)", o2.Ok, $"{o2.Seconds:F1} s");
            var bp = veh ? veh.transform.position : Vector3.zero;
            uint boatId = veh && veh.networkObject != null ? veh.networkObject.GetNetworkID() : 0u;
            yield return Step(id == "PA-05" ? "pa05" : "pa10", string.Join("|", boatId, Fx(bp.x), Fx(bp.y), Fx(bp.z), veh ? "1" : "0", 2550), 90f);
        }

        private static PlayerVehicle FindBoat()
        {
            var all = UnityEngine.Object.FindObjectsOfType<PlayerVehicle>();
            return all.Where(v => v.GetComponent<Rigidbody>() != null && !v.name.Contains("Train"))
                .OrderByDescending(v => v.name.Contains("Boat")).FirstOrDefault();
        }

        private IEnumerator Pa07()
        {
            string before = Values();
            yield return Step("pa07", before, 60f);
            Check("PA-07 host: the values are unchanged after the client's attempts", Values() == before, $"before {before}, after {Values()}");
        }

        // PA-06: the island to Space and back, a vote trip both ways.
        private IEnumerator Pa06()
        {
            if (!_space.Value) { Skip("PA-06 host: the trips there and back", "[PAENet] Space is off (enable it on the last test of a session)"); yield break; }
            // the setting (3000) is smaller than the live border (6000 from PA-02): the reload applies it
            Raise.Value = true; Height.Value = 2000; Push.Value = true; Distance.Value = 3000;
            var host = HostPlayer();
            if (typeof(ModWorld).GetMethod("Travel") == null) { Skip("PA-06 host: the trips there and back", "ModWorld.Travel needs toolkit 0.4.5; this toolkit lacks it"); yield break; }
            Check("PA-06 host: a local player to travel with", host != null);
            if (host == null) yield break;
            for (int leg = 0; leg < 2; leg++)
            {
                var to = leg == 0 ? WorldKind.Space : WorldKind.Island;
                string tag = leg == 0 ? "there" : "back";
                var r = Travel(HostPlayer(), to);   // always the host's own local player 1, looked up fresh (the character is new after a trip)
                Check($"PA-06 host: the trip {tag} starts ({to})", r == "Started", r);
                if (r != "Started") yield break;
                StartCoroutine(AnswerPrompts(() => ModWorld.Kind == to, 150f));
                yield return Step("pa06go", to.ToString(), 280f);
                var o = new Outcome();
                yield return Until(() => ModWorld.Kind == to && GameReadyLocal(), 150f, o);
                Check($"PA-06 host: the host arrives ({to})", o.Ok, $"{o.Seconds:F0} s, kind {ModWorld.Kind}");
                if (!o.Ok) yield break;
                yield return Wait(15f);
            }
            var b = new Outcome();
            yield return Until(() => BorderIs(2000f, 3000f), 90f, b);
            Check("PA-06 host: after the return the island's border is the setting (2000/3000): the pending shrink applies", b.Ok, $"{BorderText()}, setting {Values()}, {b.Seconds:F0} s");
            yield return Step("pa06back", "", 150f);
        }

        // 0.4.4 has none of ModPlayer.Position, ModPlayer.IsDead and ModWorld.Travel, so the same DLL runs on both toolkits: the first two read the character, the third goes by name.
        private static Vector3? PosOf(ModPlayer p)
        {
            var ch = (p?.GameController as PlayerController)?.GetPlayerCharacter();
            return ch ? (Vector3?)ch.GetPlayerPosition() : null;
        }

        private static bool? DeadOf(ModPlayer p)
        {
            var ch = (p?.GameController as PlayerController)?.GetPlayerCharacter();
            return ch ? (bool?)ch.IsDead() : null;
        }

        private static string Travel(ModPlayer p, WorldKind to)
        {
            var m = typeof(ModWorld).GetMethod("Travel");
            return m == null ? "not in this toolkit" : m.Invoke(null, new object[] { p, to }).ToString();
        }

        private static ModPlayer HostPlayer() => Net.Players.FirstOrDefault(p => p.IsLocal && p.LocalIndex == 0);

        /// <summary>Whatever PA-06 did, both machines end on the island, or this fails loudly (every later test needs it).</summary>
        private IEnumerator EnsureIsland()
        {
            for (int tries = 0; tries < 3 && ModWorld.Kind != WorldKind.Island; tries++)
            {
                var r = Travel(HostPlayer(), WorldKind.Island);
                Info($"back to the island, try {tries + 1}: {r}");
                if (r == "Started")
                {
                    StartCoroutine(AnswerPrompts(() => ModWorld.Kind == WorldKind.Island, 150f));
                    yield return Step("pa06go", WorldKind.Island.ToString(), 280f);
                    yield return Until(() => ModWorld.Kind == WorldKind.Island && GameReadyLocal(), 150f);
                    yield return Wait(10f);
                }
                else yield return Wait(10f);
            }
            Check("PA-06 host: this machine is on the island at the end of the Space case", ModWorld.Kind == WorldKind.Island, ModWorld.Kind.ToString());
            yield return Step("pa06island", "", 200f);
        }

        private IEnumerator CIsland()
        {
            StartCoroutine(AnswerPrompts(() => ModWorld.Kind == WorldKind.Island, 60f));
            var o = new Outcome();
            yield return Until(() => ModWorld.Kind == WorldKind.Island && GameReadyLocal(), 90f, o);
            Check("PA-06 client: this machine is on the island at the end of the Space case", o.Ok, $"{ModWorld.Kind}, {o.Seconds:F0} s");
        }

        private static bool GameReadyLocal() => LocalPc(0) && LocalPc(0).GetPlayerCharacter() != null;

        /// <summary>Clicks the first button (Yes) of every local player's basic prompt, as the trip's questions come up, until done.</summary>
        private static IEnumerator AnswerPrompts(Func<bool> done, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!done() && Time.realtimeSinceStartup - t0 < timeout)
            {
                foreach (var pc in LocalPcs().ToList())
                {
                    var p = pc ? BasicPrompt(pc) : null;
                    if (p && p.IsShowing()) yield return ClickPrompt(pc, 0, null, 2f);
                }
                yield return null;
            }
        }

        // ------------------------------------------------------------------ pairing B, C, D

        private IEnumerator Pa10()
        {
            yield return PastTheGrid("PA-10", false);
            yield return Step("pa10look", "", 60f);
        }

        private IEnumerator Pa11()
        {
            // The client is vanilla (NetPartner observer). This host moves it past the grid, as PA-05 does; the client's log has the rest.
            var remote = RemotePlayer;
            Check("PA-11 host: a vanilla client's player is here", remote != null);
            if (remote == null) yield break;
            var o = new Outcome();
            yield return MoveRemotePlayer(remote, new Vector3(2500f, 1f, 0f), Quaternion.identity, o, 8f, 25f);
            Check("PA-11 host: the vanilla client's character reaches (2500, sea level, 0) as the host sees it", o.Ok, $"{o.Seconds:F1} s");
            yield return Wait(8f);
            var pos = PosOf(remote);
            Check("PA-11 host: after 8 s the vanilla client's character is alive near x 2500", DeadOf(remote) != true && pos.HasValue && Mathf.Abs(pos.Value.x - 2500f) < 150f && pos.Value.y > -25f, $"dead {DeadOf(remote)}, at {pos}");
            Info("PA-11: the client's side is its NetPartner log: grep 'observe: border' (its walls stay as vanilla) and 'observe: position' (it is out at x 2500)");
        }

        private IEnumerator Pa12()
        {
            Check("PA-12 host: this host has the toolkit but not PAE", !HasPae && PluginLoaded(ModdingToolkitPlugin.PluginGuid));
            yield return Step("pa12", "", 60f);
        }

        // ================================================================== client

        protected override IEnumerator ClientStep(string name, string arg, int player, Action<string> detail)
        {
            switch (name)
            {
                case "pre": return ClientPre(arg);
                case "pa01": return CPa01(arg);
                case "pa02": return CPa02(arg);
                case "pa03": return CPa03();
                case "pa04": return CPa04(arg);
                case "pa05": return CPast("PA-05", arg);
                case "pa07": return CPa07(arg);
                case "pa06go": return CPa06Go(arg);
                case "pa06back": return CPa06Back();
                case "pa06island": return CIsland();
                case "pa10": return CPast("PA-10", arg);
                case "pa10look": return CPa10Look();
                case "pa12": return CPa12();
                default: return base.ClientStep(name, arg, player, detail);
            }
        }

        private static IEnumerator WaitLoaded()
        {
            var w = PaeWorld;
            yield return Until(() => w != null && w.IsLoaded, 30f);
        }

        private IEnumerator CPa01(string hostValues)
        {
            yield return WaitLoaded();
            var o = new Outcome();
            yield return Until(() => BorderIs(2000f, 4000f), 15f, o);
            Check("PA-01 client: the four values equal the host's", Values() == hostValues, $"client {Values()}, host {hostValues}");
            Check("PA-01 client: ceiling 2000 and walls 4000 (within 1 m)", o.Ok, $"{BorderText()} after {o.Seconds:F1} s; mod says {BorderStatic("Ceiling")}/{BorderStatic("WallDistance")}");
            var mesh = Bounds() ? Bounds().transform.Find("Mesh") : null;
            var mf = mesh ? mesh.GetComponent<MeshFilter>() : null;
            var mr = mesh ? mesh.GetComponent<MeshRenderer>() : null;
            if (mf && mf.sharedMesh && mr && !mr.isPartOfStaticBatch)
            {
                float expect = 4000f / mf.sharedMesh.bounds.extents.x;
                Check("PA-01 client: the force field mesh is scaled to the walls (x scale = 4000 / extents.x)", Mathf.Abs(mesh.localScale.x - expect) <= Mathf.Max(0.01f, expect * 0.001f), $"scale {mesh.localScale.x:F3}, expected {expect:F3}");
            }
            else Skip("PA-01 client: the force field mesh is scaled to the walls", "no mesh, or it is baked into a static batch on this build");
            Check("PA-01 client: the seabed object exists in the island scene", Seabed());
            int loaded = IndexOfLine("Island loaded;");
            int moved = IndexOfLine("Border moved: ceiling at y 2000, walls at ±4000");
            Check("PA-01 client: the log has 'Island loaded; ...' and then 'Border moved: ceiling at y 2000, walls at ±4000'", loaded >= 0 && moved > loaded, $"'Island loaded' at line {loaded}, 'Border moved' at line {moved}");
        }

        private IEnumerator CPa02(string dist)
        {
            var o = new Outcome();
            yield return Until(() => BorderIs(2000f, Px(dist)), 10f, o);
            Check("PA-02 client: the walls are at the host's new 6000 within 2 s of the step", o.Ok && o.Seconds <= 2f, $"{BorderText()}, {o.Seconds:F2} s");
        }

        private IEnumerator CPa03()
        {
            yield return Wait(1.5f);
            Check("PA-03 client: a smaller distance (3000) leaves the border at 6000", BorderIs(2000f, 6000f), BorderText());
            var o = new Outcome();
            yield return Until(() => Seen("This world's settings want a smaller area (ceiling 2000, walls 3000)"), 6f, o);
            Check("PA-03 client: the log says the settings want a smaller area", o.Ok, "searched the client's log");
        }

        private IEnumerator CPa04(string hostLive)
        {
            yield return WaitLoaded();
            yield return Wait(4f);
            var a = hostLive.Split('|');
            Border(out var c, out var w);
            Check("PA-04 client: the setting is the host's 3000 after the rejoin", Distance.Value == 3000, $"setting {Distance.Value}");
            Check("PA-04 client: walls equal the host's live border (S-PAE1: the late joiner builds the setting, not the live border)", Mathf.Abs(w - Px(a[1])) <= 1f, $"client walls {w:F0}, host live {Px(a[1]):F0}, setting {Distance.Value}");
            Check("PA-04 client: ceiling equals the host's live ceiling", Mathf.Abs(c - Px(a[0])) <= 1f, $"client {c:F0}, host {Px(a[0]):F0}");
        }

        // PA-05 and PA-10, client side. arg: boat network id|x|y|z|found|expected x of the client
        private IEnumerator CPast(string id, string arg)
        {
            var a = arg.Split('|');
            uint boatId = uint.Parse(a[0]);
            var hostBoat = new Vector3(Px(a[1]), Px(a[2]), Px(a[3]));
            var me = Net.LocalPlayers.FirstOrDefault();
            float ex = Px(a[5]);
            var o = new Outcome();
            yield return Until(() => me != null && PosOf(me).HasValue && Mathf.Abs(PosOf(me).Value.x - ex) <= 8f, 10f, o);
            Check($"{id} client: its own Position follows the host's +50 m move (x about {ex:F0})", o.Ok, $"at {PosOf(me)}");
            if (a[4] == "1")
            {
                PlayerVehicle found = null;
                yield return Until(() => (found = UnityEngine.Object.FindObjectsOfType<PlayerVehicle>().FirstOrDefault(v => v.networkObject != null && v.networkObject.GetNetworkID() == boatId)) != null, 10f);
                float d = found ? Vector3.Distance(found.transform.position, hostBoat) : float.NaN;
                Check($"{id} client: the boat's network object exists here within 3 m of its host position", found && d <= 3f, found ? $"{d:F1} m from {hostBoat}" : $"no vehicle with network id {boatId}");
            }
            else Skip($"{id} client: the boat's network object exists here", "the host found no vehicle to leave out there");
            // not frozen: the swimming character moves a little and isn't dead
            var p0 = PosOf(me) ?? Vector3.zero;
            float moved = 0f;
            for (int i = 0; i < 12; i++) { yield return Wait(0.25f); var p = PosOf(me) ?? p0; moved = Mathf.Max(moved, Vector3.Distance(p, p0)); }
            Check($"{id} client: the character out there isn't frozen or dead (it moves > 1 cm in 3 s)", me != null && DeadOf(me) != true && moved > 0.01f, $"moved {moved:F3} m, dead {DeadOf(me)}");
            if (id == "PA-10")
            {
                Check("PA-10 client: this machine's border is vanilla (walls 1495, ceiling 495): the old field is still drawn", IsVanilla(), BorderText());
                Check("PA-10 client: PAE isn't loaded here", !HasPae);
                Check("PA-10 client: no seabed was laid here", !Seabed());
            }
        }

        private IEnumerator CPa07(string hostValues)
        {
            var me = Net.LocalPlayers.FirstOrDefault();
            Check("PA-07 client: player 1 can't change the host's rules (no 'This world' page)", me != null && !me.CanChangeHostRules, $"CanChangeHostRules {me?.CanChangeHostRules}");
            var w = PaeWorld;
            Check("PA-07 client: the world's values can't be edited here", w != null && !w.CanEdit, $"CanEdit {w?.CanEdit}");
            int n = _log.Count;
            try { DebugLogConsole.ExecuteCommand($"config {PaeGuid} Walls.Distance 2000"); }
            catch (Exception e) { Info("console threw: " + e.Message); }
            yield return Wait(1f);
            bool said = _log.Since(n).Any(l => l.IndexOf("per-world setting", StringComparison.OrdinalIgnoreCase) >= 0);
            Check("PA-07 client: the console 'config ... Walls.Distance 2000' is refused as a per-world setting", said, said ? "the refusal text was logged" : "no refusal line in the log: " + string.Join(" / ", _log.Since(n).Take(4)));
            var before = Distance.Value;
            Distance.Value = 2000;
            yield return Wait(0.5f);
            Check("PA-07 client: setting the value in code on a client is ignored", Values() == hostValues, $"client {Values()}, host {hostValues}");
        }

        private IEnumerator CPa06Go(string to)
        {
            var kind = (WorldKind)Enum.Parse(typeof(WorldKind), to);
            StartCoroutine(AnswerPrompts(() => ModWorld.Kind == kind, 150f));
            var o = new Outcome();
            yield return Until(() => ModWorld.Kind == kind && GameReadyLocal(), 200f, o);
            Check($"PA-06 client: arrives in {to}", o.Ok, $"{o.Seconds:F0} s, kind {ModWorld.Kind}");
            if (o.Ok) yield return Wait(15f);
        }

        private IEnumerator CPa06Back()
        {
            var o = new Outcome();
            yield return Until(() => BorderIs(2000f, 3000f), 90f, o);
            Check("PA-06 client: after the return the island's border is the setting (2000/3000)", o.Ok, $"{BorderText()}, {o.Seconds:F0} s");
        }

        private IEnumerator CPa10Look()
        {
            // The camera just outside the vanilla wall at x 1495, looking back at the island: is it pushed in by the old wall?
            var me = Net.LocalPlayers.FirstOrDefault();
            var ch = LocalPc(0) ? LocalPc(0).GetPlayerCharacter() : null;
            if (ch == null || me == null) { Check("PA-10 client: a character to place outside the old wall", false); yield break; }
            ch.SetPlayerPositionAndRotation(new Vector3(1530f, 1f, 0f), Quaternion.Euler(0f, 270f, 0f), true);
            yield return Wait(4f);
            var cam = LocalCameras().FirstOrDefault();
            var camPos = cam ? cam.transform.position : Vector3.zero;
            Info($"PA-10: player at {PosOf(me)}, camera at {camPos}; the old wall's inner face is x 1495");
            Check("PA-10 client: player 1 stands outside the old wall (x > 1495)", PosOf(me).HasValue && PosOf(me).Value.x > 1496f, $"at {PosOf(me)}");
            Check("PA-10 client: the camera is outside the old wall too (x > 1495), not pushed in", cam && camPos.x > 1495f, $"camera at {camPos}");
            yield return Shot("pa10-outside-old-wall");
        }

        private IEnumerator CPa12()
        {
            var w = PaeWorld;
            yield return Wait(3f);
            Check("PA-12 client: the host has the toolkit but not PAE (HostHasMod false)", Net.HostToolkit == PeerState.Present && !Net.HostHasMod(PaeGuid), $"toolkit {Net.HostToolkit}, has PAE {Net.HostHasMod(PaeGuid)}");
            Check("PA-12 client: values are loaded with defaults (Raise and PushOut false)", w != null && w.IsLoaded && !Raise.Value && !Push.Value, $"IsLoaded {w?.IsLoaded}, values {Values()}");
            Check("PA-12 client: the border is vanilla", IsVanilla(), BorderText());
            Check("PA-12 client: no seabed was laid", !Seabed());
        }

        // ================================================================== pairing E: a vanilla host

        protected override IEnumerator ClientCases()
        {
            yield return Guard("PRE", ClientPreVanilla(), 90f);
            yield return Guard("PA-13", Pa13(), 90f);
        }

        private IEnumerator ClientPreVanilla()
        {
            if (PreDone) yield break;
            PreMark();
            yield return Until(() => Net.HostToolkit != PeerState.Unknown, 60f);
            Check("PRE-1 client: a host without the toolkit is Absent (or its toolkit is present and the mods match)", Net.HostToolkit != PeerState.Unknown, Net.HostToolkit.ToString());
            if (Net.HostToolkit == PeerState.Absent)
                Check("PRE-1 client: HostHasMod is false for all four mods", FourGuids.All(g => !Net.HostHasMod(g)), string.Join(",", FourGuids.Where(g => Net.HostHasMod(g))));
            var w = HasPae ? PaeWorld : null;
            if (w != null && Net.HostToolkit == PeerState.Absent) Check("PRE-2 client: a host without the toolkit gives no world values (IsLoaded false)", !w.IsLoaded, $"IsLoaded {w.IsLoaded}");
            Check("PRE-3 client: the world is the island, in free roam", ModWorld.Kind == WorldKind.Island && ModWorld.IsFreeRoam, $"{ModWorld.Kind}, free roam {ModWorld.IsFreeRoam}");
        }

        private IEnumerator Pa13()
        {
            if (Net.HostToolkit == PeerState.Present) { Skip("PA-13 client: a vanilla host", "the host has the toolkit (pairing D without the test, or B): PA-12 covers that"); yield break; }
            Check("PA-13 client: PAE is loaded here", HasPae);
            if (!HasPae) yield break;
            yield return Wait(5f);
            var w = PaeWorld;
            Check("PA-13 client: IsLoaded is false (a vanilla host sends no values)", w != null && !w.IsLoaded, $"IsLoaded {w?.IsLoaded}");
            Check("PA-13 client: the border is vanilla", IsVanilla(), BorderText());
            int n = Count("Island loaded; waiting for this world's settings.");
            Check("PA-13 client: the log has 'Island loaded; waiting for this world's settings.' once", n == 1, $"{n} time(s)");
            var errs = _log.Lines.Where(l => l.StartsWith("[Error", StringComparison.Ordinal) && l.IndexOf("[selftest]", StringComparison.Ordinal) < 0
                && (l.IndexOf("playable", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("Could not apply", StringComparison.Ordinal) >= 0 || l.IndexOf("culling", StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            Check("PA-13 client: the mod logs no errors", errs.Count == 0, errs.Count == 0 ? "" : string.Join(" / ", errs.Take(3)));
        }
    }
}
