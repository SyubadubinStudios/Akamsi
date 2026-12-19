using System.Diagnostics;
using Akamsi.AI.Llm;
using Akamsi.Core;
using Akamsi.Scripting.Compilation;
using Raylib_cs;

namespace Akamsi.Studio;

public sealed partial class StudioApp
{
    /// <summary>A canned plan used by the smoke test and offline screenshots (clearly labeled as a demo in the UI).</summary>
    private const string DemoPlan = """
        {"summary":"Pasar malam kecil di lapangan: 4 lapak berjajar, lampu gantung, dan 2 pedagang dengan dialog lucu. Langit diubah ke senja.",
         "operations":[
          {"op":"environment","timeOfDay":18.4,"sky":"Sore"},
          {"op":"add","prefab":"gerobak_bakso","x":18,"z":-14,"yaw":3.14,"name":"Lapak Bakso Malam"},
          {"op":"add","prefab":"warung","x":24,"z":-14,"yaw":3.14,"name":"Lapak Mainan"},
          {"op":"add","prefab":"lampu_jalan","x":21,"z":-10},
          {"op":"add","prefab":"lampu_jalan","x":15,"z":-10},
          {"op":"add","prefab":"npc","x":20,"z":-12,"name":"Bang Odong","dialogue":"Odong-odong, dua ribu satu lagu!|Lagunya bebas, asal bukan lagu galau."},
          {"op":"add","prefab":"npc","x":25,"z":-11,"name":"Teh Kembang","dialogue":"Gulali warna-warni! Manisnya kayak janji… eh.","properties":{"place":"pasar_malam"}},
          {"op":"add","prefab":"roket_teleport","x":99,"z":-5},
          {"op":"script","name":"PasarMalam.cs","source":"using Akamsi.Scripting;\npublic class PasarMalam : GameBehaviour\n{\n    public override void OnTimeChanged(int hour)\n    {\n        if (hour == 19) Self.Say(\"Pasar malam buka! Ayo merapat!\", 4);\n    }\n}","attachTo":["Bang Odong"]},
          {"op":"story","text":"Pasar malam buka jam 19.00; Bang Odong mengumumkan dengan pengeras suara fiktif."}
         ]}
        """;

    private void Pump(int frames, float dt = 1 / 60f)
    {
        for (int i = 0; i < frames; i++) Frame(dt);
    }

    private void Capture(string dir, string name)
    {
        _pendingCapture = Path.Combine(dir, name + ".png");
        Frame(1 / 60f);
    }

    public int RunSmokeTest()
    {
        var sw = Stopwatch.StartNew();
        try
        {
            Pump(5);
            int before = _scene.Doc.Objects.Count;
            Console.WriteLine($"[studio] template {_scene.TemplateId}: {before} objects, {_scene.World.Count(default)} entities");

            // Build with Prompt pipeline (parse → validate → apply → undo) without calling a model.
            var plan = PromptEngine.Parse(DemoPlan);
            PromptEngine.Validate(plan, _scene);
            int errs = plan.Errors;
            int applied = PromptEngine.Apply(plan, _scene);
            Console.WriteLine($"[studio] prompt plan: {plan.Ops.Count} ops, {errs} rejected (expected 1 unknown prefab), {applied} applied, objects {before} -> {_scene.Doc.Objects.Count}");
            if (errs != 1 || _scene.Doc.Objects.Count != before + 6) throw new Exception("prompt plan validation/apply mismatch");
            _scene.Undo();
            if (_scene.Doc.Objects.Count != before) throw new Exception("undo did not restore the scene");

            // Sandbox rejects forbidden APIs in generated scripts.
            var bad = PromptEngine.Parse("""{"summary":"x","operations":[{"op":"script","name":"Jahat.cs","source":"using Akamsi.Scripting;\npublic class Jahat : GameBehaviour { public override void OnStart() { System.IO.File.Delete(\"x\"); } }"}]}""");
            PromptEngine.Validate(bad, _scene);
            if (bad.Errors != 1) throw new Exception("sandbox did not reject System.IO in a generated script");
            Console.WriteLine("[studio] sandbox rejected forbidden script: OK");

            // Template script passes.
            var tmpl = ScriptCompiler.Check([("T.cs", StudioStrings.ScriptTemplate("Tes"))]);
            if (tmpl.Any(d => d.IsError)) throw new Exception("script template has errors: " + string.Join("; ", tmpl.Where(d => d.IsError)));

            // Playtest round trip.
            StartPlaytest();
            Pump(30);
            if (_playtest is null) throw new Exception("playtest did not start");
            Console.WriteLine($"[studio] playtest: {_playtest.Session.World.Count(default)} entities");
            StopPlaytest();

            // Save / reopen.
            string path = Path.Combine(ScenesDir, "_smoke.akscene");
            _scene.FilePath = path;
            Save();
            Open(path);
            File.Delete(path);
            Console.WriteLine($"[studio] save/open OK · {sw.Elapsed.TotalSeconds:0.0}s");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[studio] FAILED: " + ex.Message);
            return 1;
        }
    }

    public int RunScreenshotSuite(string dir)
    {
        Directory.CreateDirectory(dir);
        Pump(20);

        // 11: editor with a selected NPC and the inspector
        var npc = _scene.Doc.Objects.Find(o => o.Properties.GetValueOrDefault("character") == "abang_bakso") ?? _scene.Doc.Objects.Find(o => o.Prefab == "npc");
        if (npc is not null)
        {
            _selected = npc.Id;
            _pivot = _scene.WorldPosition(npc);
            _cam.Distance = 22; _cam.Yaw = 2.4f; _cam.Pitch = 0.5f;
            LoadInspector();
        }
        _tab = RightTab.Inspector;
        Pump(10);
        Capture(dir, "11-studio-editor");

        // 12: Build with Prompt: live call when a key is configured (AKAMSI_LLM_KEYFILE / env), demo plan otherwise.
        _tab = RightTab.Prompt;
        string art = AkamsiPaths.Asset("art", "pasar-malam-ref.png");
        bool live = _llm.Selected?.HasKey == true && _llm.Selected.Kind != LlmProviderKind.Ollama;
        string prompt = Loc.T("studio.prompt.ex1");
        if (live)
        {
            if (File.Exists(art)) AttachFile(art);
            _promptEdit.Text = prompt;
            SendPrompt();
            var sw = Stopwatch.StartNew();
            Pump(8);
            Capture(dir, "12a-studio-prompt-thinking");
            while (_promptTask is not null && sw.Elapsed < TimeSpan.FromMinutes(5)) { Frame(1 / 60f); Thread.Sleep(30); }
            Console.WriteLine(_plan is not null ? $"[studio] live plan from {_activeModel}: {_plan.Ops.Count} ops" : $"[studio] live prompt failed: {_promptError}");
        }
        if (_plan is null)
        {
            _activeModel = "Demo (offline)";
            _history.Clear();
            _history.Add(("user", prompt + "  [+1 " + Loc.T("studio.attachments") + "]"));
            _plan = PromptEngine.Parse(DemoPlan);
            PromptEngine.Validate(_plan, _scene);
            _history.Add(("assistant", _plan.Summary));
        }
        Pump(6);
        Capture(dir, "12-studio-build-with-prompt");
        ApplyPlan();
        _tab = RightTab.World;
        _selected = -1;
        _pivot = new System.Numerics.Vector3(20, 0, -12);
        _cam.Distance = 26; _cam.Yaw = 3.4f; _cam.Pitch = 0.42f;
        Pump(10);
        Capture(dir, "13-studio-after-prompt");

        // 13b: Publish tab. With AKAMSI_PLATFORM_URL set, a demo creator account publishes this world for real.
        _tab = RightTab.Publish;
        if (Client.Platform.PlatformClient.ConfiguredUrl is not null)
        {
            var pc = Platform();
            pc.RegisterAsync("DemoKreator", "rahasia-123", 1994).GetAwaiter().GetResult();
            _signInError = pc.SignInAsync("DemoKreator", "rahasia-123").GetAwaiter().GetResult();
            if (_signInError is null)
            {
                _pubTitle = "Pasar Malam Rakyat";
                _pubDescription = "Pasar malam kampung buatan Build with Prompt";
                CommitScriptEditor();
                _lastPublish = pc.PublishAsync(_pubTitle, _pubDescription, _scene.Doc).GetAwaiter().GetResult();
                Console.WriteLine($"[studio] publish: {(_lastPublish.Accepted ? "accepted #" + _lastPublish.Id : "refused: " + _lastPublish.Message)}");
            }
        }
        Pump(6);
        Capture(dir, "13b-studio-publish");

        // 14: script editor
        _tab = RightTab.Script;
        _scriptIndex = Math.Max(0, _scene.Doc.Scripts.Count - 1); // the script the prompt just generated
        LoadScriptEditor();
        _diagTimer = 0.01f;
        _diagVersion = _codeEdit.Version;
        Pump(10);
        Capture(dir, "14-studio-script");

        // 15: playtest inside Studio (on the original kampung: undo the prompt plan first, exercising Ctrl+Z)
        _scene.Undo();
        SyncSelection();
        StartPlaytest();
        Pump(90);
        Capture(dir, "15-studio-playtest");
        StopPlaytest();

        Console.WriteLine($"[studio-screenshots] written to {Path.GetFullPath(dir)}");
        return 0;
    }
}
