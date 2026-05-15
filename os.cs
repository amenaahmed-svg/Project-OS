// ============================================================
//  RAG Simulator — CS351 OS Project
//  C# WinForms — Deadlock Detection + Avoidance
//  File: RAGSimulator.cs
//  Compile: csc RAGSimulator.cs -r:System.Windows.Forms.dll -r:System.Drawing.dll
//  Or open in Visual Studio / Rider as a WinForms project.
// ============================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace RAGSimulator
{
    // ── Data Models ──────────────────────────────────────────
    public enum NodeType { Process, Resource }
    public enum EdgeType { Allocation, Request }  // Allocation = R→P, Request = P→R

    public class Node
    {
        public string Id;
        public NodeType Type;
        public PointF Pos;
        public int Instances = 1;   // only relevant for Resource nodes
        public string Label => Id;
    }

    public class Edge
    {
        public string From, To;
        public EdgeType Type;
    }

    // ── Main Form ────────────────────────────────────────────
    public class MainForm : Form
    {
        // ── State ──
        List<Node> nodes = new List<Node>();
        List<Edge> edges = new List<Edge>();
        int procCount = 0, resCount = 0;

        enum ToolMode { AddProcess, AddResource, DrawAllocation, DrawRequest, Delete }
        ToolMode currentMode = ToolMode.AddProcess;

        Node edgeStart = null;
        Node dragging   = null;
        PointF dragOffset;
        PointF mousePos;
        HashSet<string> deadlockNodes = new HashSet<string>();

        // ── UI Controls ──
        Panel  canvasPanel;
        Panel  leftPanel, rightPanel;
        Label  hintLabel, statusTitle, statusDesc, statPLabel, statRLabel, statELabel;
        ListBox logBox;
        DataGridView matrixGrid;
        Button btnDetect, btnAvoid, btnDemo, btnClear;
        RadioButton[] modeButtons;

        const int PR = 26;          // process radius
        const int RW = 60, RH = 38; // resource rect size

        // ── Constructor ──────────────────────────────────────
        public MainForm()
        {
            Text = "RAG Simulator — CS351 OS Project";
            Size = new Size(1100, 680);
            MinimumSize = new Size(900, 600);
            BackColor = Color.FromArgb(26, 26, 46);
            Font = new Font("Segoe UI", 9f);

            BuildLayout();
            SetMode(ToolMode.AddProcess);
        }

        // ── Layout ───────────────────────────────────────────
        void BuildLayout()
        {
            // ── Header ──
            var header = new Panel
            {
                Dock = DockStyle.Top, Height = 48,
                BackColor = Color.FromArgb(22, 33, 62)
            };
            var titleLbl = new Label
            {
                Text = "🔗  Resource Allocation Graph Simulator",
                ForeColor = Color.FromArgb(233, 69, 96),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                AutoSize = true, Location = new Point(14, 14)
            };
            var subLbl = new Label
            {
                Text = "CS351 — OS Project  |  Deadlock Detection & Avoidance",
                ForeColor = Color.FromArgb(130, 130, 150),
                Font = new Font("Segoe UI", 9f),
                AutoSize = true, Location = new Point(340, 17)
            };
            header.Controls.Add(titleLbl);
            header.Controls.Add(subLbl);
            Controls.Add(header);

            // ── Main area ──
            var mainPanel = new Panel { Dock = DockStyle.Fill };
            Controls.Add(mainPanel);

            // ── Left sidebar ──
            leftPanel = new Panel
            {
                Width = 200, Dock = DockStyle.Left,
                BackColor = Color.FromArgb(22, 33, 62),
                Padding = new Padding(10)
            };
            mainPanel.Controls.Add(leftPanel);
            BuildSidebar();

            // ── Right panel ──
            rightPanel = new Panel
            {
                Width = 260, Dock = DockStyle.Right,
                BackColor = Color.FromArgb(22, 33, 62),
                Padding = new Padding(10)
            };
            mainPanel.Controls.Add(rightPanel);
            BuildRightPanel();

            // ── Canvas ──
            canvasPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(18, 18, 42)
            };
            canvasPanel.Paint += Canvas_Paint;
            canvasPanel.MouseDown += Canvas_MouseDown;
            canvasPanel.MouseMove += Canvas_MouseMove;
            canvasPanel.MouseUp   += (s,e) => dragging = null;
            canvasPanel.MouseLeave += (s,e) => dragging = null;
            mainPanel.Controls.Add(canvasPanel);

            // ── Hint bar ──
            hintLabel = new Label
            {
                Dock = DockStyle.Bottom, Height = 28,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(22, 33, 62),
                ForeColor = Color.FromArgb(100, 100, 120),
                Font = new Font("Consolas", 9f)
            };
            canvasPanel.Controls.Add(hintLabel);
        }

        void BuildSidebar()
        {
            int y = 10;

            void SectionLabel(string txt)
            {
                var l = new Label
                {
                    Text = txt, AutoSize = false, Width = 178, Height = 22, Left = 2, Top = y,
                    ForeColor = Color.FromArgb(80, 80, 100),
                    Font = new Font("Segoe UI", 7.5f, FontStyle.Bold)
                };
                leftPanel.Controls.Add(l);
                y += 24;
            }

            RadioButton ModeBtn(string text, ToolMode tm, Color dot)
            {
                var pnl = new Panel { Left = 2, Top = y, Width = 178, Height = 32, Cursor = Cursors.Hand };
                pnl.BackColor = Color.Transparent;
                var rb = new RadioButton
                {
                    Text = text, Left = 18, Top = 6, Width = 155,
                    ForeColor = Color.FromArgb(200, 200, 210),
                    Font = new Font("Segoe UI", 9f),
                    Tag = tm, Cursor = Cursors.Hand
                };
                rb.CheckedChanged += (s, e) => { if (rb.Checked) SetMode((ToolMode)rb.Tag); };
                var dotLbl = new Label
                {
                    Left = 4, Top = 11, Width = 10, Height = 10,
                    BackColor = dot
                };
                dotLbl.Region = System.Drawing.Region.FromHrgn(
                    CreateEllipseRgn(0, 0, 10, 10));
                pnl.Controls.Add(rb);
                pnl.Controls.Add(dotLbl);
                leftPanel.Controls.Add(pnl);
                y += 34;
                return rb;
            }

            SectionLabel("ADD NODES");
            var rb1 = ModeBtn("Add Process",    ToolMode.AddProcess,     Color.FromArgb(79, 195, 247));
            var rb2 = ModeBtn("Add Resource",   ToolMode.AddResource,    Color.FromArgb(255, 183, 77));

            SectionLabel("DRAW EDGES");
            var rb3 = ModeBtn("Allocation (R→P)", ToolMode.DrawAllocation, Color.FromArgb(102, 187, 106));
            var rb4 = ModeBtn("Request   (P→R)", ToolMode.DrawRequest,    Color.FromArgb(239, 83, 80));

            SectionLabel("EDIT");
            var rb5 = ModeBtn("Delete Node",    ToolMode.Delete,         Color.FromArgb(120, 120, 120));

            modeButtons = new[] { rb1, rb2, rb3, rb4, rb5 };
            rb1.Checked = true;

            y += 6;
            void ActionBtn(string text, Color bg, Color fg, EventHandler handler)
            {
                var btn = new Button
                {
                    Text = text, Left = 2, Top = y, Width = 178, Height = 34,
                    BackColor = bg, ForeColor = fg,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderColor = Color.FromArgb(fg.R, fg.G, fg.B, 120);
                btn.Click += handler;
                leftPanel.Controls.Add(btn);
                y += 38;
            }

            var sep = new Panel { Left = 2, Top = y, Width = 178, Height = 1, BackColor = Color.FromArgb(40,50,80) };
            leftPanel.Controls.Add(sep);
            y += 8;

            ActionBtn("🔍 Detect Deadlock",  Color.FromArgb(27,94,32),  Color.FromArgb(165,214,167), (s,e)=>RunDetection());
            ActionBtn("🛡️ Check Avoidance",  Color.FromArgb(26,35,126), Color.FromArgb(159,168,218), (s,e)=>RunAvoidance());
            ActionBtn("⚡ Load Example",      Color.FromArgb(55,71,79),  Color.FromArgb(207,216,220), (s,e)=>LoadDemo());
            ActionBtn("🗑️ Clear All",         Color.FromArgb(30,30,50),  Color.FromArgb(100,100,130), (s,e)=>ClearAll());
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        static extern IntPtr CreateEllipseRgn(int x1, int y1, int x2, int y2);

        void BuildRightPanel()
        {
            int y = 10;

            Label SectionTitle(string txt)
            {
                var l = new Label
                {
                    Text = txt, AutoSize = false, Width = 238, Height = 18, Left = 2, Top = y,
                    ForeColor = Color.FromArgb(80, 80, 110),
                    Font = new Font("Segoe UI", 7.5f, FontStyle.Bold)
                };
                rightPanel.Controls.Add(l);
                y += 20;
                return l;
            }

            SectionTitle("RESULT");

            var statusCard = new Panel
            {
                Left = 2, Top = y, Width = 238, Height = 80,
                BackColor = Color.FromArgb(30, 30, 55)
            };
            statusTitle = new Label
            {
                Left = 10, Top = 8, Width = 218, Height = 22,
                ForeColor = Color.FromArgb(180,180,200),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            statusDesc = new Label
            {
                Left = 10, Top = 30, Width = 218, Height = 45,
                ForeColor = Color.FromArgb(120,120,140),
                Font = new Font("Segoe UI", 8.5f)
            };
            statusTitle.Text = "⏳ Waiting";
            statusDesc.Text  = "Build the graph, then click Detect or Check Avoidance.";
            statusCard.Controls.Add(statusTitle);
            statusCard.Controls.Add(statusDesc);
            rightPanel.Controls.Add(statusCard);
            y += 88;

            // Stats row
            SectionTitle("STATS");
            void StatBox(string key, ref Label lbl, int x)
            {
                var box = new Panel
                {
                    Left = x, Top = y, Width = 72, Height = 48,
                    BackColor = Color.FromArgb(26,26,50)
                };
                lbl = new Label
                {
                    Text = "0", TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Top, Height = 28,
                    ForeColor = Color.FromArgb(79,195,247),
                    Font = new Font("Consolas", 14f, FontStyle.Bold)
                };
                var kl = new Label
                {
                    Text = key, TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Fill,
                    ForeColor = Color.FromArgb(80,80,110),
                    Font = new Font("Segoe UI", 7.5f, FontStyle.Bold)
                };
                box.Controls.Add(kl);
                box.Controls.Add(lbl);
                rightPanel.Controls.Add(box);
            }
            StatBox("PROC",  ref statPLabel, 2);
            StatBox("RES",   ref statRLabel, 82);
            StatBox("EDGES", ref statELabel, 162);
            y += 56;

            // Matrix
            SectionTitle("ALLOCATION MATRIX");
            matrixGrid = new DataGridView
            {
                Left = 2, Top = y, Width = 238, Height = 120,
                BackgroundColor = Color.FromArgb(22,22,45),
                ForeColor = Color.FromArgb(200,200,210),
                GridColor = Color.FromArgb(40,50,80),
                Font = new Font("Consolas", 8f),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BorderStyle = BorderStyle.None
            };
            matrixGrid.DefaultCellStyle.BackColor = Color.FromArgb(22,22,45);
            matrixGrid.DefaultCellStyle.ForeColor = Color.FromArgb(180,180,200);
            matrixGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(40,60,100);
            matrixGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30,40,70);
            matrixGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(255,183,77);
            matrixGrid.ColumnHeadersHeight = 22;
            rightPanel.Controls.Add(matrixGrid);
            y += 128;

            // Log
            SectionTitle("EVENT LOG");
            logBox = new ListBox
            {
                Left = 2, Top = y, Width = 238,
                BackColor = Color.FromArgb(18,18,40),
                ForeColor = Color.FromArgb(100,100,130),
                Font = new Font("Consolas", 8f),
                BorderStyle = BorderStyle.None,
                ScrollAlwaysVisible = true
            };
            logBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
            logBox.Height = rightPanel.Height - y - 20;
            rightPanel.Controls.Add(logBox);

            rightPanel.Resize += (s,e) => { logBox.Height = rightPanel.Height - logBox.Top - 10; };

            Log("[ready] Start building your graph.", Color.FromArgb(79,195,247));
        }

        // ── Set Mode ─────────────────────────────────────────
        static readonly Dictionary<ToolMode,string> HintTexts = new()
        {
            { ToolMode.AddProcess,     "Click canvas to place a Process (circle)" },
            { ToolMode.AddResource,    "Click canvas to place a Resource — a dialog will ask for instances" },
            { ToolMode.DrawAllocation, "Click Resource → then Process  (Allocation: R→P)" },
            { ToolMode.DrawRequest,    "Click Process → then Resource  (Request: P→R)" },
            { ToolMode.Delete,         "Click any node to delete it and its edges" }
        };

        void SetMode(ToolMode m)
        {
            currentMode = m;
            edgeStart = null;
            if (hintLabel != null)
                hintLabel.Text = HintTexts.ContainsKey(m) ? HintTexts[m] : "";
        }

        // ── Hit Testing ──────────────────────────────────────
        Node HitTest(PointF p)
        {
            for (int i = nodes.Count - 1; i >= 0; i--)
            {
                var n = nodes[i];
                if (n.Type == NodeType.Process)
                {
                    if (Distance(p, n.Pos) < PR + 6) return n;
                }
                else
                {
                    var r = ResourceRect(n);
                    r.Inflate(6, 6);
                    if (r.Contains(p.X, p.Y)) return n;
                }
            }
            return null;
        }

        float Distance(PointF a, PointF b) => (float)Math.Sqrt((a.X-b.X)*(a.X-b.X) + (a.Y-b.Y)*(a.Y-b.Y));
        RectangleF ResourceRect(Node n) => new RectangleF(n.Pos.X - RW/2f, n.Pos.Y - RH/2f, RW, RH);

        // ── Canvas Events ────────────────────────────────────
        void Canvas_MouseDown(object sender, MouseEventArgs e)
        {
            var p = new PointF(e.X, e.Y);
            var hit = HitTest(p);

            if (currentMode == ToolMode.Delete)
            {
                if (hit != null) DeleteNode(hit);
                return;
            }

            if (currentMode == ToolMode.DrawAllocation || currentMode == ToolMode.DrawRequest)
            {
                if (hit != null)
                {
                    if (edgeStart == null)
                    {
                        if (currentMode == ToolMode.DrawAllocation && hit.Type != NodeType.Resource)
                        { Log("[error] Allocation must start from a Resource.", Color.FromArgb(239,83,80)); return; }
                        if (currentMode == ToolMode.DrawRequest && hit.Type != NodeType.Process)
                        { Log("[error] Request must start from a Process.", Color.FromArgb(239,83,80)); return; }
                        edgeStart = hit;
                        Log($"[edge] Selected {hit.Id} as start.", Color.FromArgb(79,195,247));
                    }
                    else
                    {
                        if (currentMode == ToolMode.DrawAllocation && hit.Type != NodeType.Process)
                        { Log("[error] Allocation must end at a Process.", Color.FromArgb(239,83,80)); edgeStart=null; return; }
                        if (currentMode == ToolMode.DrawRequest && hit.Type != NodeType.Resource)
                        { Log("[error] Request must end at a Resource.", Color.FromArgb(239,83,80)); edgeStart=null; return; }

                        if (hit.Id != edgeStart.Id && !edges.Any(ed => ed.From == edgeStart.Id && ed.To == hit.Id))
                        {
                            var etype = currentMode == ToolMode.DrawAllocation ? EdgeType.Allocation : EdgeType.Request;
                            edges.Add(new Edge { From = edgeStart.Id, To = hit.Id, Type = etype });
                            Log($"[edge] {edgeStart.Id} → {hit.Id} ({(currentMode==ToolMode.DrawAllocation?"Allocation":"Request")})",
                                Color.FromArgb(102,187,106));
                        }
                        edgeStart = null;
                        UpdateUI(); canvasPanel.Invalidate();
                    }
                }
                else edgeStart = null;
                return;
            }

            if (hit != null) { dragging = hit; dragOffset = new PointF(p.X - hit.Pos.X, p.Y - hit.Pos.Y); return; }

            if (currentMode == ToolMode.AddProcess)
            {
                var id = "P" + procCount++;
                nodes.Add(new Node { Id=id, Type=NodeType.Process, Pos=p });
                Log($"[add] Process {id}", Color.FromArgb(79,195,247));
                deadlockNodes.Clear(); UpdateUI(); canvasPanel.Invalidate();
            }
            else if (currentMode == ToolMode.AddResource)
            {
                string inst = Microsoft.VisualBasic.Interaction.InputBox(
                    "How many instances does this resource have?", "Resource Instances", "1");
                if (!int.TryParse(inst, out int instances) || instances < 1 || instances > 10)
                { Log("[error] Invalid instance count (must be 1–10).", Color.FromArgb(239,83,80)); return; }
                var id = "R" + resCount++;
                nodes.Add(new Node { Id=id, Type=NodeType.Resource, Pos=p, Instances=instances });
                Log($"[add] Resource {id} ({instances} instance{(instances>1?"s":"")}).", Color.FromArgb(79,195,247));
                deadlockNodes.Clear(); UpdateUI(); canvasPanel.Invalidate();
            }
        }

        void Canvas_MouseMove(object sender, MouseEventArgs e)
        {
            mousePos = new PointF(e.X, e.Y);
            if (dragging != null) { dragging.Pos = new PointF(e.X - dragOffset.X, e.Y - dragOffset.Y); }
            canvasPanel.Invalidate();
        }

        void DeleteNode(Node n)
        {
            nodes.Remove(n);
            edges.RemoveAll(e => e.From == n.Id || e.To == n.Id);
            Log($"[delete] Removed {n.Id}.", Color.FromArgb(255,183,77));
            deadlockNodes.Clear(); UpdateUI(); canvasPanel.Invalidate();
        }

        // ── Drawing ──────────────────────────────────────────
        void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            DrawGrid(g);
            foreach (var edge in edges) DrawEdge(g, edge);

            // Ghost edge
            if (edgeStart != null && (currentMode == ToolMode.DrawAllocation || currentMode == ToolMode.DrawRequest))
            {
                var ep = EdgePoint(edgeStart, mousePos);
                using var pen = new Pen(
                    currentMode == ToolMode.DrawAllocation
                        ? Color.FromArgb(128, 102, 187, 106)
                        : Color.FromArgb(128, 239, 83, 80), 1.5f);
                if (currentMode == ToolMode.DrawRequest) pen.DashStyle = DashStyle.Dash;
                g.DrawLine(pen, ep, mousePos);
            }

            foreach (var node in nodes) DrawNode(g, node);
        }

        void DrawGrid(Graphics g)
        {
            using var b = new SolidBrush(Color.FromArgb(12, 255, 255, 255));
            for (int x = 20; x < canvasPanel.Width; x += 30)
            for (int y = 20; y < canvasPanel.Height; y += 30)
                g.FillEllipse(b, x-1.5f, y-1.5f, 3, 3);
        }

        void DrawEdge(Graphics g, Edge edge)
        {
            var s = nodes.FirstOrDefault(n => n.Id == edge.From);
            var t = nodes.FirstOrDefault(n => n.Id == edge.To);
            if (s == null || t == null) return;

            bool dead = deadlockNodes.Contains(s.Id) && deadlockNodes.Contains(t.Id);
            Color col = dead ? Color.FromArgb(239,83,80)
                : edge.Type == EdgeType.Allocation ? Color.FromArgb(102,187,106) : Color.FromArgb(239,83,80);

            var sp = EdgePoint(s, t.Pos);
            var tp = EdgePoint(t, s.Pos);

            using var pen = new Pen(col, dead ? 2.5f : 1.8f);
            if (edge.Type == EdgeType.Request) pen.DashStyle = DashStyle.Dash;
            g.DrawLine(pen, sp, tp);

            // Arrowhead
            float ang = (float)Math.Atan2(tp.Y - sp.Y, tp.X - sp.X);
            var arr = new PointF[]
            {
                tp,
                new PointF(tp.X - (float)Math.Cos(ang - 0.4)*11, tp.Y - (float)Math.Sin(ang - 0.4)*11),
                new PointF(tp.X - (float)Math.Cos(ang + 0.4)*11, tp.Y - (float)Math.Sin(ang + 0.4)*11),
            };
            using var fb = new SolidBrush(col);
            g.FillPolygon(fb, arr);
        }

        PointF EdgePoint(Node n, PointF target)
        {
            float dx = target.X - n.Pos.X, dy = target.Y - n.Pos.Y;
            float d = (float)Math.Sqrt(dx*dx + dy*dy);
            if (d == 0) return n.Pos;
            if (n.Type == NodeType.Process)
                return new PointF(n.Pos.X + dx/d * PR, n.Pos.Y + dy/d * PR);
            float hw = RW/2f, hh = RH/2f;
            float t = Math.Min(hw / Math.Abs(dx == 0 ? 0.001f : dx), hh / Math.Abs(dy == 0 ? 0.001f : dy));
            return new PointF(n.Pos.X + dx*t, n.Pos.Y + dy*t);
        }

        void DrawNode(Graphics g, Node n)
        {
            bool dead = deadlockNodes.Contains(n.Id);
            if (n.Type == NodeType.Process)
            {
                Color fill   = dead ? Color.FromArgb(60, 239,83,80)  : Color.FromArgb(40, 79,195,247);
                Color border = dead ? Color.FromArgb(239,83,80)       : Color.FromArgb(79,195,247);
                Color text   = dead ? Color.FromArgb(239,150,150)     : Color.FromArgb(130,210,250);
                using var fb = new SolidBrush(fill);
                using var pb = new Pen(border, dead ? 2.5f : 2f);
                g.FillEllipse(fb, n.Pos.X-PR, n.Pos.Y-PR, PR*2, PR*2);
                g.DrawEllipse(pb, n.Pos.X-PR, n.Pos.Y-PR, PR*2, PR*2);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var tf = new SolidBrush(text);
                g.DrawString(n.Label, new Font("Consolas",9f,FontStyle.Bold), tf,
                    new RectangleF(n.Pos.X-PR, n.Pos.Y-PR, PR*2, PR*2), sf);
            }
            else
            {
                Color fill   = dead ? Color.FromArgb(50,239,83,80)   : Color.FromArgb(35,255,183,77);
                Color border = dead ? Color.FromArgb(239,83,80)       : Color.FromArgb(255,183,77);
                Color text   = dead ? Color.FromArgb(239,150,150)     : Color.FromArgb(255,210,128);
                var rect = ResourceRect(n);
                using var fb = new SolidBrush(fill); g.FillRectangle(fb, rect);
                using var pb = new Pen(border, dead ? 2.5f : 2f); g.DrawRectangle(pb, rect.X, rect.Y, rect.Width, rect.Height);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var tf = new SolidBrush(text);
                // Label above center
                g.DrawString(n.Label, new Font("Consolas",9f,FontStyle.Bold), tf,
                    new RectangleF(rect.X, rect.Y, rect.Width, rect.Height-10), sf);
                // Instance dots
                int inst = n.Instances;
                float gap = 9f, sx = n.Pos.X - (inst-1)*gap/2;
                using var db = new SolidBrush(dead ? Color.FromArgb(239,83,80) : Color.FromArgb(255,183,77));
                for (int i = 0; i < inst; i++)
                    g.FillEllipse(db, sx+i*gap-3.5f, n.Pos.Y+8, 7, 7);
            }
        }

        // ── DEADLOCK DETECTION ───────────────────────────────
        void RunDetection()
        {
            deadlockNodes.Clear();
            if (!nodes.Any()) { Log("[error] Graph is empty!", Color.FromArgb(239,83,80)); return; }

            var adj = new Dictionary<string, List<string>>();
            nodes.ForEach(n => adj[n.Id] = new List<string>());
            edges.ForEach(e => adj[e.From].Add(e.To));

            var visited  = new HashSet<string>();
            var recStack = new HashSet<string>();
            var cycles   = new List<List<string>>();

            void Dfs(string node, List<string> path)
            {
                visited.Add(node); recStack.Add(node);
                foreach (var nb in adj[node])
                {
                    if (!visited.Contains(nb)) Dfs(nb, new List<string>(path) { nb });
                    else if (recStack.Contains(nb))
                    {
                        int ci = path.IndexOf(nb);
                        cycles.Add(ci >= 0 ? path.Skip(ci).ToList() : new List<string>{nb,node});
                    }
                }
                recStack.Remove(node);
            }
            foreach (var n in adj.Keys) if (!visited.Contains(n)) Dfs(n, new List<string>{n});

            if (cycles.Count > 0)
            {
                foreach (var id in cycles.SelectMany(c => c)) deadlockNodes.Add(id);
                SetStatus("⛔ DEADLOCK DETECTED",
                    string.Join("\n", cycles.Select((c,i) => $"Cycle {i+1}: {string.Join("→",c)}→{c[0]}")),
                    Color.FromArgb(62,17,17), Color.FromArgb(239,83,80), Color.FromArgb(239,150,150));
                Log($"[detect] ⛔ DEADLOCK — {cycles.Count} cycle(s) found.", Color.FromArgb(239,83,80));
            }
            else
            {
                SetStatus("✅ NO DEADLOCK", "No cycles found. System is in a safe state.",
                    Color.FromArgb(27,62,32), Color.FromArgb(102,187,106), Color.FromArgb(165,214,167));
                Log("[detect] ✅ No deadlock. System is safe.", Color.FromArgb(102,187,106));
            }
            canvasPanel.Invalidate();
        }

        // ── DEADLOCK AVOIDANCE (Banker's Algorithm) ──────────
        void RunAvoidance()
        {
            deadlockNodes.Clear();
            var procs = nodes.Where(n => n.Type == NodeType.Process).ToList();
            var ress  = nodes.Where(n => n.Type == NodeType.Resource).ToList();
            if (!procs.Any() || !ress.Any())
            { Log("[avoidance] Need at least one process and one resource.", Color.FromArgb(239,83,80)); return; }

            // available[r] = instances - currently allocated
            var available = new Dictionary<string,int>();
            ress.ForEach(r => available[r.Id] = r.Instances);
            edges.Where(e => e.Type == EdgeType.Allocation).ToList().ForEach(e => available[e.From]--);

            // alloc[p][r] and need[p][r]
            var alloc = new Dictionary<string,Dictionary<string,int>>();
            var need  = new Dictionary<string,Dictionary<string,int>>();
            procs.ForEach(p => {
                alloc[p.Id] = ress.ToDictionary(r=>r.Id, _=>0);
                need[p.Id]  = ress.ToDictionary(r=>r.Id, _=>0);
            });
            edges.ForEach(e => {
                if (e.Type == EdgeType.Allocation) alloc[e.To][e.From] = 1;
                if (e.Type == EdgeType.Request)    need[e.From][e.To]  = 1;
            });

            // Banker's safe-sequence search
            var finished = new HashSet<string>();
            var safeSeq  = new List<string>();
            bool progress = true;

            while (progress)
            {
                progress = false;
                foreach (var p in procs)
                {
                    if (finished.Contains(p.Id)) continue;
                    bool canRun = ress.All(r => need[p.Id][r.Id] <= available[r.Id]);
                    if (canRun)
                    {
                        ress.ForEach(r => available[r.Id] += alloc[p.Id][r.Id]);
                        finished.Add(p.Id);
                        safeSeq.Add(p.Id);
                        progress = true;
                    }
                }
            }

            if (finished.Count == procs.Count)
            {
                SetStatus("🛡️ SAFE STATE",
                    "Safe sequence: " + string.Join(" → ", safeSeq),
                    Color.FromArgb(13,27,75), Color.FromArgb(92,107,192), Color.FromArgb(159,168,218));
                Log($"[avoidance] 🛡️ Safe. Sequence: {string.Join("→",safeSeq)}", Color.FromArgb(102,187,106));
            }
            else
            {
                var unsafe_ = procs.Where(p => !finished.Contains(p.Id)).Select(p=>p.Id).ToList();
                unsafe_.ForEach(id => deadlockNodes.Add(id));
                SetStatus("⚠️ UNSAFE STATE",
                    "No safe sequence! At risk: " + string.Join(", ", unsafe_),
                    Color.FromArgb(62,42,0), Color.FromArgb(230,101,0), Color.FromArgb(255,204,128));
                Log($"[avoidance] ⚠️ UNSAFE. At-risk: {string.Join(", ",unsafe_)}", Color.FromArgb(239,83,80));
            }
            canvasPanel.Invalidate();
        }

        void SetStatus(string title, string desc, Color bg, Color border, Color fg)
        {
            statusTitle.Text  = title;
            statusDesc.Text   = desc;
            statusTitle.ForeColor = fg;
            statusDesc.ForeColor  = Color.FromArgb(200, fg.R, fg.G, fg.B);
            statusTitle.Parent.BackColor = bg;
        }

        // ── Demo ──────────────────────────────────────────────
        void LoadDemo()
        {
            ClearAll(silent: true);
            float cx = canvasPanel.Width/2f, cy = canvasPanel.Height/2f;
            nodes = new List<Node>
            {
                new Node{Id="P0",Type=NodeType.Process, Pos=new PointF(cx-160,cy-60)},
                new Node{Id="P1",Type=NodeType.Process, Pos=new PointF(cx-160,cy+60)},
                new Node{Id="P2",Type=NodeType.Process, Pos=new PointF(cx+20, cy)   },
                new Node{Id="R0",Type=NodeType.Resource,Pos=new PointF(cx+170,cy-80),Instances=1},
                new Node{Id="R1",Type=NodeType.Resource,Pos=new PointF(cx+170,cy+80),Instances=2},
            };
            procCount=3; resCount=2;
            edges = new List<Edge>
            {
                new Edge{From="R0",To="P0",Type=EdgeType.Allocation},
                new Edge{From="R1",To="P1",Type=EdgeType.Allocation},
                new Edge{From="P0",To="R1",Type=EdgeType.Request   },
                new Edge{From="P1",To="R0",Type=EdgeType.Request   },
                new Edge{From="R0",To="P2",Type=EdgeType.Allocation},
            };
            Log("[demo] Example loaded — P0↔P1 deadlock.", Color.FromArgb(79,195,247));
            Log("  P0 holds R0, waits for R1", Color.FromArgb(79,195,247));
            Log("  P1 holds R1, waits for R0  → CYCLE!", Color.FromArgb(255,183,77));
            UpdateUI(); canvasPanel.Invalidate();
        }

        // ── Clear ─────────────────────────────────────────────
        void ClearAll(bool silent = false)
        {
            nodes.Clear(); edges.Clear(); procCount=0; resCount=0;
            deadlockNodes.Clear(); edgeStart=null; dragging=null;
            SetStatus("⏳ Waiting",
                "Build the graph and press Detect or Check Avoidance.",
                Color.FromArgb(26,26,46), Color.FromArgb(50,60,100), Color.FromArgb(180,180,200));
            if (!silent) Log("[clear] Graph cleared.", Color.FromArgb(255,183,77));
            UpdateUI(); canvasPanel.Invalidate();
        }

        // ── UI Updates ────────────────────────────────────────
        void UpdateUI()
        {
            statPLabel.Text = nodes.Count(n => n.Type == NodeType.Process).ToString();
            statRLabel.Text = nodes.Count(n => n.Type == NodeType.Resource).ToString();
            statELabel.Text = edges.Count.ToString();
            BuildMatrix();
        }

        void BuildMatrix()
        {
            var ps = nodes.Where(n => n.Type == NodeType.Process).ToList();
            var rs = nodes.Where(n => n.Type == NodeType.Resource).ToList();
            matrixGrid.Columns.Clear();
            matrixGrid.Rows.Clear();
            if (!ps.Any() || !rs.Any()) return;

            matrixGrid.Columns.Add("proc", "");
            foreach (var r in rs) matrixGrid.Columns.Add(r.Id, r.Id + $"({r.Instances})");

            foreach (var p in ps)
            {
                var row = new string[rs.Count + 1];
                row[0] = p.Id;
                for (int i = 0; i < rs.Count; i++)
                {
                    var r = rs[i];
                    bool a = edges.Any(e => e.From == r.Id && e.To == p.Id && e.Type == EdgeType.Allocation);
                    bool q = edges.Any(e => e.From == p.Id && e.To == r.Id && e.Type == EdgeType.Request);
                    row[i+1] = a ? "A" : q ? "R" : "·";
                }
                matrixGrid.Rows.Add(row);
            }
        }

        void Log(string msg, Color color)
        {
            logBox.Items.Add(msg);
            logBox.TopIndex = logBox.Items.Count - 1;
        }

        // ── Entry Point ───────────────────────────────────────
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
