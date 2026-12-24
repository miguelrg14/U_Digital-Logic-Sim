// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using LogicSim.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LogicSim.HomeComputer
{
    /// <summary>
    ///     A home computer: its screen, the program on it and the processor under it, running on NAND gates.
    ///     Run it, stop it on a line, step it phase by phase, change the program and zoom into the gates
    /// </summary>
    [DemoScene("HC_HomeComputer")]
    public class HomeComputerDemo : MonoBehaviour
    {
        const double Budget = 0.005;
        const float TurboFrom = 0.95f;
        static readonly Rect WholeView = new Rect(-6.15f, -6.35f, 12.3f, 12.55f), ScreenArea = new Rect(-3.6f, 0.55f, 7.2f, 5.4f);
        static readonly Color[] Shades =
        {
            new Color32(14, 28, 26, 255), new Color32(44, 100, 76, 255), new Color32(104, 186, 120, 255), new Color32(216, 255, 200, 255),
        };
        static readonly string[] Tabs = { "Run", "Source", "Listing" };
        static readonly string[] Places = { "Whole machine", "Processor", "ALU", "Adder", "Full adder", "NAND gates" };

        Computer computer;
        DiagramView diagram;
        ShapeBatch shapes;
        Camera cam;
        Camera2D camera2D;
        Texture2D picture, scanline;
        readonly Color32[] dots = new Color32[Isa.Width * Isa.Height];
        readonly ProcessorState state = new ProcessorState();

        int programIndex, tab;
        float speed = 0.93f;
        bool running = true, goTo;
        double owed, ticksOwed;
        float rateTime, rate;
        long rateFrom;
        int heldFrames, heldKeys;
        Rect goal;
        string source;
        Assembly assembly;
        Vector2 sourceScroll;
        int listFirst;
        bool followPc = true;

        // Numbers for the measurement flag
        bool bench;
        double msRun;
        readonly System.Diagnostics.Stopwatch part = new System.Diagnostics.Stopwatch();
        int benchFrames;
        float benchTime, benchWorst;
        long benchFrom;

        void Awake()
        {
            shapes = new ShapeBatch();
            cam = Camera.main;
            if (!cam.TryGetComponent(out camera2D)) camera2D = cam.gameObject.AddComponent<Camera2D>();
            camera2D.View = goal = WholeView;
            camera2D.MinZoom = 0.001f;
            camera2D.AllowRightDragPan = true;
            cam.backgroundColor = new Color32(14, 15, 22, 255);
            cam.nearClipPlane = 0.1f;

            computer = new Computer();
            diagram = new DiagramView(computer, shapes);
            picture = new Texture2D(Isa.Width, Isa.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            scanline = new Texture2D(1, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            scanline.SetPixels32(new[] { new Color32(0, 0, 0, 70), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0) });
            scanline.Apply();
            Load(0);
            ReadArguments();
            // Measuring, the frame rate is left free unless asked to hold it at 60
            Application.targetFrameRate = bench && Array.IndexOf(Environment.GetCommandLineArgs(), "-hcCap") < 0 ? -1 : 60;
        }

        void OnDestroy()
        {
            LabInput.Typing = false;
            Application.targetFrameRate = -1;
            shapes?.Dispose();
            if (picture != null) Destroy(picture);
            if (scanline != null) Destroy(scanline);
        }

        /// <summary> Flags for captures and measurements without anybody at the keyboard </summary>
        void ReadArguments()
        {
            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
            bool Flag(string name) => Array.IndexOf(args, name) >= 0;
            if (int.TryParse(Arg("-hcProgram"), out int p)) Load(Mathf.Clamp(p, 0, Programs.All.Length - 1));
            if (int.TryParse(Arg("-hcRun"), out int n))
            {
                // On the interpreter, so a long way in takes no time
                computer.SetTurbo(true);
                for (int i = 0; i < n && !computer.Halted; i++)
                {
                    if (i % 700 == 0) computer.Tick();
                    computer.StepInstruction();
                }
                computer.SetTurbo(false);
            }
            if (Flag("-hcTurbo")) speed = 1f;
            if (Flag("-hcPause")) running = false;
            if (int.TryParse(Arg("-hcPhases"), out int phases))
                for (int i = 0; i < phases; i++) computer.StepPhase();
            if (int.TryParse(Arg("-hcTab"), out int t)) tab = Mathf.Clamp(t, 0, 2);
            if (Flag("-hcError"))
            {
                var lines = new List<string>(source.Split('\n'));
                lines.Insert(9, "        JUMP nowhere");
                source = string.Join("\n", lines);
                tab = 1;
                Assemble();
            }
            if (int.TryParse(Arg("-hcBreak"), out int line)) computer.Breakpoints.Add(line);
            if (int.TryParse(Arg("-hcPlace"), out int place)) Look(Mathf.Clamp(place, 0, Places.Length - 1), true);
            bench = Flag("-hcBench");
            // A measurement goes on even if another window takes the focus
            if (bench) Application.runInBackground = true;
        }

        void Load(int index)
        {
            programIndex = index;
            source = Programs.All[index].Source;
            assembly = Assembler.Assemble(source);
            computer.Load(assembly);
            Restart();
        }

        void Assemble()
        {
            var made = Assembler.Assemble(source);
            assembly = made;
            if (!made.Ok) return;
            computer.Load(made);
            Restart();
            running = true;
        }

        void Restart()
        {
            owed = ticksOwed = 0;
            rateFrom = 0;
            rate = 0f;
            listFirst = 0;
            followPc = true;
        }

        bool Turbo => speed >= TurboFrom;
        float Target => Mathf.Pow(10f, Mathf.Min(speed, TurboFrom) / TurboFrom * 5f);

        void Update()
        {
            ReadKeys();
            computer.SetTurbo(Turbo && running);
            part.Restart();
            if (running) Advance(Time.deltaTime);
            msRun += part.Elapsed.TotalMilliseconds;
            if (computer.Turbo) computer.ShowOnGates();
            else computer.Gates.Settle(computer.Memory);
            MoveCamera();
            DrawScene();
            UpdatePicture();
            MeasureRate();
            if (bench) Bench();
        }

        void Advance(float dt)
        {
            ticksOwed += Math.Min(dt, 0.1f) * 60.0;
            while (ticksOwed >= 1.0)
            {
                computer.Tick();
                ticksOwed -= 1.0;
            }
            if (computer.Halted) return;
            int wanted;
            if (computer.Turbo) wanted = int.MaxValue;
            else
            {
                owed += Math.Min(dt, 0.1f) * Target;
                wanted = (int)owed;
                if (wanted == 0) return;
            }
            int done = computer.Run(wanted, Budget);
            // What did not fit in the frame is dropped: the machine runs slower, the picture does not
            owed = computer.Turbo ? 0 : Math.Max(0, Math.Min(owed - done, 1.0));
            if (computer.AtBreakpoint)
            {
                running = false;
                computer.SetTurbo(false);
                followPc = true;
                tab = 2;
            }
            // Stop between fetch and execute, so the diagram shows an instruction at work
            else if (!computer.Turbo && !computer.Halted && computer.Phase == 0) computer.StepPhase();
        }

        void ReadKeys()
        {
            int keys = 0;
            if (!LabInput.Typing)
            {
                if (LabInput.KeyHeld(Key.UpArrow) || LabInput.KeyHeld(Key.W)) keys |= 1;
                if (LabInput.KeyHeld(Key.DownArrow) || LabInput.KeyHeld(Key.S)) keys |= 2;
                if (LabInput.KeyHeld(Key.LeftArrow) || LabInput.KeyHeld(Key.A)) keys |= 4;
                if (LabInput.KeyHeld(Key.RightArrow) || LabInput.KeyHeld(Key.D)) keys |= 8;
                if (LabInput.KeyHeld(Key.Space)) keys |= 16;
            }
            // A quick tap stays down for a few frames, so a slow machine still sees it
            if (keys != 0)
            {
                heldKeys = keys;
                heldFrames = 4;
            }
            else if (heldFrames > 0 && --heldFrames == 0) heldKeys = 0;
            computer.Memory[Isa.Keys] = (ushort)heldKeys;
        }

        void MeasureRate()
        {
            rateTime += Time.unscaledDeltaTime;
            if (rateTime < 0.5f) return;
            rate = Mathf.Max(0, computer.Instructions - rateFrom) / rateTime;
            rateFrom = computer.Instructions;
            rateTime = 0f;
        }

        void Bench()
        {
            if (Time.frameCount < 30) return;
            if (benchTime == 0f)
            {
                benchFrom = computer.Instructions;
                msRun = 0;
            }
            benchTime += Time.unscaledDeltaTime;
            benchWorst = Mathf.Max(benchWorst, Time.unscaledDeltaTime);
            benchFrames++;
            if (benchTime < 4f) return;
            Debug.Log($"[HC] bench {Screen.width}x{Screen.height} {(computer.Turbo ? "turbo" : "gates")}: {benchFrames / benchTime:0.0} fps, worst {benchWorst * 1000f:0.0} ms, " +
                      $"{(computer.Instructions - benchFrom) / benchTime:N0} instructions per second shown, " +
                      $"{(computer.Instructions - benchFrom) / Math.Max(1e-6, msRun / 1000.0):N0} a second while running, on {SystemInfo.graphicsDeviceName}");
            msRun = 0;
            benchTime = 0f;
            benchFrames = 0;
            benchWorst = 0f;
        }

        // ------------------------------------------------------------------ camera

        void Look(int place, bool atOnce = false)
        {
            Rect r;
            switch (place)
            {
                case 1: r = new Rect(-6.1f, -6.3f, 12.2f, 6.4f); break;
                case 2: r = DiagramView.Alu; break;
                case 3: r = diagram.Find(ProcessorChips.Alu, DiagramView.Alu, "ADDER 16"); break;
                case 4: r = diagram.Find(ProcessorChips.Alu, DiagramView.Alu, "ADDER 16", "FULL ADDER"); break;
                case 5: r = diagram.Find(ProcessorChips.Alu, DiagramView.Alu, "ADDER 16", "FULL ADDER", "HALF ADDER", "XOR"); break;
                default: r = WholeView; break;
            }
            goal = r;
            goTo = true;
            camera2D.ResetView();
            if (atOnce) camera2D.View = goal;
        }

        void MoveCamera()
        {
            camera2D.AllowPan = LabInput.MousePosition.x > PanelGUI.LeftInset;
            if (!goTo) return;
            if (LabInput.Scroll != 0f && camera2D.AllowPan) { goTo = false; return; }
            float t = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f);
            var v = camera2D.View;
            // The size eases by its logarithm, the centre in step with it, so a deep zoom stays on target
            float size = v.width * Mathf.Pow(goal.width / v.width, t);
            float share = Mathf.Approximately(v.width, goal.width) ? t : (v.width - size) / (v.width - goal.width);
            var centre = Vector2.Lerp(v.center, goal.center, share);
            float height = size * Mathf.Lerp(v.height / v.width, goal.height / goal.width, t);
            camera2D.View = new Rect(centre.x - size / 2f, centre.y - height / 2f, size, height);
            if (Mathf.Abs(size / goal.width - 1f) < 0.002f)
            {
                camera2D.View = goal;
                goTo = false;
            }
        }

        // ------------------------------------------------------------------ world

        void Rounded(Rect r, float radius, Color colour)
        {
            colour = DiagramView.Lin(colour);
            shapes.FillRect(new Rect(r.x + radius, r.y, r.width - 2f * radius, r.height), colour);
            shapes.FillRect(new Rect(r.x, r.y + radius, radius, r.height - 2f * radius), colour);
            shapes.FillRect(new Rect(r.xMax - radius, r.y + radius, radius, r.height - 2f * radius), colour);
            Quarter(r.x + radius, r.y + radius, radius, 2, colour);
            Quarter(r.xMax - radius, r.y + radius, radius, 3, colour);
            Quarter(r.xMax - radius, r.yMax - radius, radius, 0, colour);
            Quarter(r.x + radius, r.yMax - radius, radius, 1, colour);
        }

        // A quarter of a disc cut into thin rectangles, so see-through corners do not overlap
        void Quarter(float x, float y, float radius, int quadrant, Color colour)
        {
            const int Slices = 8;
            float sx = quadrant == 0 || quadrant == 3 ? 1f : -1f, sy = quadrant < 2 ? 1f : -1f;
            for (int i = 0; i < Slices; i++)
            {
                float from = radius * i / Slices, to = radius * (i + 1) / Slices, middle = (from + to) * 0.5f;
                float wide = Mathf.Sqrt(Mathf.Max(0f, radius * radius - middle * middle));
                shapes.FillRect(Rect.MinMaxRect(Mathf.Min(x, x + sx * wide), Mathf.Min(y + sy * from, y + sy * to),
                                                Mathf.Max(x, x + sx * wide), Mathf.Max(y + sy * from, y + sy * to)), colour);
            }
        }

        void DrawScene()
        {
            shapes.Clear();
            // The monitor: a glow on the wall behind it, the case, the dark glass and a lamp
            var bezel = new Rect(ScreenArea.x - 0.3f, ScreenArea.y - 0.25f, ScreenArea.width + 0.6f, ScreenArea.height + 0.5f);
            for (int i = 5; i >= 1; i--)
            {
                float grow = i * 0.09f;
                Rounded(new Rect(bezel.x - grow, bezel.y - grow * 0.5f, bezel.width + 2f * grow, bezel.height + grow * 1.2f), 0.45f + grow,
                        new Color(0.35f, 0.85f, 0.55f, 0.018f));
            }
            Rounded(bezel, 0.35f, new Color32(196, 188, 168, 255));
            Rounded(new Rect(ScreenArea.x - 0.1f, ScreenArea.y - 0.1f, ScreenArea.width + 0.2f, ScreenArea.height + 0.2f), 0.14f, new Color32(44, 42, 40, 255));
            shapes.Disc(new Vector3(bezel.xMax - 0.18f, bezel.y + 0.12f), 0.05f, DiagramView.Lin(running && !computer.Halted ? new Color32(120, 255, 140, 255) : new Color32(255, 150, 70, 255)), 12);

            // Its keys, lit while they are down, and the two cells the program reads
            Arrow(new Vector2(-4.85f, 2.3f), 1, 0f, 0.55f);
            Arrow(new Vector2(-4.85f, 2.3f), 2, 0f, 0f);
            Arrow(new Vector2(-4.85f, 2.3f), 4, -0.55f, 0f);
            Arrow(new Vector2(-4.85f, 2.3f), 8, 0.55f, 0f);
            diagram.Draw(cam);
        }

        void Arrow(Vector2 centre, int bit, float dx, float dy)
        {
            bool down = (heldKeys & bit) != 0;
            Rounded(new Rect(centre.x + dx - 0.24f, centre.y + dy - 0.24f, 0.48f, 0.48f), 0.08f,
                    down ? new Color32(255, 196, 86, 255) : new Color32(178, 170, 150, 255));
            Vector2 d = bit == 1 ? Vector2.up : bit == 2 ? Vector2.down : bit == 4 ? Vector2.left : Vector2.right;
            var tip = new Vector3(centre.x + dx + d.x * 0.11f, centre.y + dy + d.y * 0.11f);
            var side = new Vector3(-d.y, d.x) * 0.1f;
            var back = tip - (Vector3)d * 0.17f;
            var ink = DiagramView.Lin(new Color32(40, 38, 36, 255));
            shapes.ThickLine(back + side, tip, 0.05f, ink);
            shapes.ThickLine(back - side, tip, 0.05f, ink);
        }

        void UpdatePicture()
        {
            // The texture's first row is the bottom one, the machine's the top one
            for (int y = 0; y < Isa.Height; y++)
            for (int x = 0; x < Isa.Width; x++)
                dots[(Isa.Height - 1 - y) * Isa.Width + x] = Shades[computer.Pixel(x, y)];
            picture.SetPixels32(dots);
            picture.Apply(false);
        }

        // ------------------------------------------------------------------ text and panel

        GUIStyle mono, listing, listingNow, editor, errorText;
        float stylesScale = -1f;
        readonly List<string> listingLines = new List<string>();
        Assembly listed;
        string[] sourceLines;

        void BuildStyles(float scale)
        {
            if (mono != null && Mathf.Approximately(scale, stylesScale)) return;
            stylesScale = scale;
            var font = LabSkin.Monospace(14);
            mono = new GUIStyle(GUI.skin.label) { fontSize = OverlayScale.Font(14, scale), wordWrap = false };
            if (font != null) mono.font = font;
            listing = new GUIStyle(mono) { margin = new RectOffset(0, 0, 0, 0), padding = new RectOffset(4, 4, 1, 1), clipping = TextClipping.Clip };
            listingNow = new GUIStyle(listing) { border = new RectOffset(4, 4, 4, 4), normal = { textColor = Color.white, background = LabSkin.RoundedRect(3, new Color32(58, 84, 130, 255)) } };
            errorText = new GUIStyle(GUI.skin.label) { normal = { textColor = new Color32(255, 128, 102, 255) } };
            editor = new GUIStyle(GUI.skin.textArea) { fontSize = OverlayScale.Font(14, scale), wordWrap = false };
            if (font != null) editor.font = font;
        }

        Rect ToGui(Rect world)
        {
            Vector3 a = cam.WorldToScreenPoint(new Vector3(world.x, world.yMax)), b = cam.WorldToScreenPoint(new Vector3(world.xMax, world.y));
            return new Rect(a.x, Screen.height - a.y, b.x - a.x, a.y - b.y);
        }

        void OnGUI()
        {
            float scale = OverlayScale.Current;
            GUI.skin = LabSkin.Get(scale);
            BuildStyles(scale);

            if (Event.current.type == EventType.Repaint)
            {
                var glass = ToGui(ScreenArea);
                GUI.DrawTexture(glass, picture, ScaleMode.StretchToFill, false);
                if (glass.height < Screen.height * 1.5f)
                    GUI.DrawTextureWithTexCoords(glass, scanline, new Rect(0, 0, 1, glass.height / 3f), true);
            }
            diagram.DrawText(PanelGUI.LeftInset, Screen.width - PanelGUI.ScreenWidth);

            PanelGUI.Begin();
            PanelGUI.Title("Home Computer", "16 bits, from NAND gates up");
            tab = PanelGUI.Toolbar(tab, Tabs);
            if (tab == 0) RunTab();
            else if (tab == 1) SourceTab();
            else ListingTab();
            PanelGUI.End();

            LabInput.Typing = GUI.GetNameOfFocusedControl() == "source" && tab == 1;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape && LabInput.Typing) GUI.FocusControl(null);
            if (Event.current.type == EventType.MouseDown) GUI.FocusControl(null);
        }

        void Controls()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "Pause" : "Run"))
            {
                running = !running;
                followPc = true;
            }
            if (GUILayout.Button("Step"))
            {
                running = false;
                computer.SetTurbo(false);
                computer.StepInstruction();
                followPc = true;
            }
            if (GUILayout.Button("Phase"))
            {
                running = false;
                computer.StepPhase();
                followPc = true;
            }
            if (GUILayout.Button("Reset"))
            {
                computer.Reset();
                Restart();
            }
            GUILayout.EndHorizontal();
        }

        void RunTab()
        {
            PanelGUI.Header("Program");
            var names = new string[Programs.All.Length];
            for (int i = 0; i < names.Length; i++) names[i] = Programs.All[i].Name;
            int picked = GUILayout.SelectionGrid(programIndex, names, 3);
            if (picked != programIndex) Load(picked);
            PanelGUI.Muted(Programs.All[programIndex].Description);

            PanelGUI.Header("Run");
            PanelGUI.Value("Speed", Turbo ? "turbo" : Target >= 40000f ? "flat out" : Target < 10f ? $"{Target:0.#} a second" : $"{Target:N0} a second");
            speed = GUILayout.HorizontalSlider(speed, 0f, 1f);
            Controls();
            PanelGUI.Value("Running at", computer.Halted ? "stopped" : !running ? "paused" : $"{rate:N0} a second");
            PanelGUI.Value("Runs on", computer.Turbo ? "the interpreter" : "NAND gates");
            PanelGUI.Value("Processor", $"{computer.Gates.Nands:N0} NAND");

            PanelGUI.Header("Look inside");
            for (int row = 0; row < 3; row++)
            {
                GUILayout.BeginHorizontal();
                for (int i = row * 2; i < row * 2 + 2; i++)
                    if (GUILayout.Button(Places[i])) Look(i);
                GUILayout.EndHorizontal();
            }
            PanelGUI.Muted("Or turn the wheel over any block.");
        }

        void SourceTab()
        {
            PanelGUI.Header("Source");
            if (!assembly.Ok)
                foreach (var error in assembly.Errors)
                    GUILayout.Label(error, errorText);
            if (GUILayout.Button("Assemble and run")) Assemble();
            float height = Mathf.Max(120f, Screen.height - (assembly.Ok ? 270f : 300f + 22f * assembly.Errors.Count) * PanelGUI.Scale);
            sourceScroll = GUILayout.BeginScrollView(sourceScroll, GUILayout.Height(height));
            GUI.SetNextControlName("source");
            source = GUILayout.TextArea(source, editor);
            GUILayout.EndScrollView();
            if (!assembly.Ok && GUILayout.Button("Go to the first error"))
                sourceScroll = new Vector2(0f, Mathf.Max(0, assembly.ErrorLine - 5) * editor.lineHeight);
        }

        void BuildListing()
        {
            if (listed == computer.Program) return;
            listed = computer.Program;
            listingLines.Clear();
            sourceLines = source.Split('\n');
            for (int a = 0; a < listed.Words.Count; a++)
            {
                // The text of a line goes with its first word; words after it show the word alone
                int line = listed.Lines[a];
                string text = a > 0 && listed.Lines[a - 1] == line ? "  \"" : line <= sourceLines.Length ? sourceLines[line - 1].Trim() : "";
                int comment = text.IndexOf(';');
                if (comment >= 0) text = text.Substring(0, comment).TrimEnd();
                listingLines.Add($"{a:X3} {listed.Words[a]:X4}  {text}");
            }
        }

        void ListingTab()
        {
            BuildListing();
            Controls();
            computer.Snapshot(state);
            GUILayout.Label($"R0 {state.R[0]:X4}  R1 {state.R[1]:X4}  R2 {state.R[2]:X4}\nR3 {state.R[3]:X4}  R4 {state.R[4]:X4}  R5 {state.R[5]:X4}\n" +
                            $"R6 {state.R[6]:X4}  R7 {state.R[7]:X4}  PC {state.PC:X4}\nZ {(state.Z ? 1 : 0)}  N {(state.N ? 1 : 0)}  C {(state.C ? 1 : 0)}  V {(state.V ? 1 : 0)}", mono);
            PanelGUI.Muted("Click a line to stop there.");

            const int Rows = 20;
            // Halfway through an instruction, PC has already moved on
            int now = Mathf.Max(0, state.PC - (computer.Phase != 0 ? 1 : 0));
            if (followPc && (now < listFirst + 2 || now > listFirst + Rows - 3)) listFirst = now - Rows / 3;
            listFirst = Mathf.Clamp(listFirst, 0, Mathf.Max(0, listingLines.Count - Rows));
            for (int a = listFirst; a < Mathf.Min(listFirst + Rows, listingLines.Count); a++)
            {
                bool stop = computer.Breakpoints.Contains(a);
                if (GUILayout.Button((stop ? "• " : "  ") + listingLines[a], a == now && !running ? listingNow : listing))
                    if (!computer.Breakpoints.Remove(a)) computer.Breakpoints.Add(a);
            }
            float to = GUILayout.HorizontalSlider(listFirst, 0, Mathf.Max(1, listingLines.Count - Rows));
            if (Mathf.RoundToInt(to) != listFirst)
            {
                listFirst = Mathf.RoundToInt(to);
                followPc = false;
            }
        }
    }
}
