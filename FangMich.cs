// Fang mich – sechs Fragen, und der Nein-Knopf will einfach nicht gedrückt werden.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        UI.Init();
        Application.Run(new Game());
    }
}

class Game : Form
{
    struct Q { public string Ask, Yes, Trick; public Q(string a, string y, string t) { Ask = a; Yes = y; Trick = t; } }

    static readonly Q[] Questions =
    {
        new Q("Findest du diese App gut?", "Wusste ich's doch. Danke!", "jump"),
        new Q("Gibst du mir dein letztes Stück Pizza?", "Sehr großzügig. Ich nehm die mit Salami.", "flee"),
        new Q("Gehst du heute früh schlafen?", "Versprochen ist versprochen. Ich hab's aufgeschrieben.", "swap"),
        new Q("Bin ich dein Lieblingsprogramm?", "Ich sag's aber nicht dem Taschenrechner.", "shrink"),
        new Q("Darf ich ab jetzt auf deinem Desktop wohnen?", "Super. Ich bring meine Ente mit.", "window"),
        new Q("Machst du nachher deine Hausaufgaben?", "Ich vertrau dir. Ein bisschen.", "decoy"),
    };

    static readonly string[] Taunts =
    {
        "Knapp daneben!", "Zu langsam!", "Haha, nö.", "Versuch's weiter.", "Fast!", "Nicht mit mir.",
        "Ich bin schneller.", "Hihi.", "Nope.", "Gib einfach auf.", "Netter Versuch.", "Ich hab Training."
    };

    readonly Random R = new Random();
    readonly Btn yes = new Btn("Ja"), no = new Btn("Nein"), again = new Btn("Nochmal"), quit = new Btn("Beenden");
    readonly List<Btn> decoys = new List<Btn>();
    readonly Timer timer = new Timer { Interval = 15 };
    int level, escapes, cooldown, reactionTicks;
    string taunt, reaction;
    int tauntTicks;
    float fx, fy, fvx, fvy, noScale = 1f;
    bool swapped, done;

    public Game()
    {
        Text = "Fang mich";
        Icon = UI.AppIcon();
        BackColor = UI.Bg;
        ClientSize = new Size(UI.P(620), UI.P(420));
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        KeyPreview = true;

        yes.Accent = Color.FromArgb(46, 196, 120);
        yes.Size = no.Size = new Size(UI.P(140), UI.P(50));
        yes.Font = no.Font = UI.F(13, true);
        no.Back = Color.FromArgb(220, 70, 90);
        again.Accent = Color.FromArgb(108, 92, 231);
        again.Size = quit.Size = new Size(UI.P(150), UI.P(46));
        yes.Click += delegate { Answer(); };
        no.Click += delegate { NoClicked(); };
        again.Click += delegate { escapes = 0; Start(0); };
        quit.Click += delegate { Close(); };
        Controls.AddRange(new Control[] { yes, no, again, quit });
        timer.Tick += delegate { Tick(); };
        Start(0);
        timer.Start();
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UI.Dark(this); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }

    Rectangle Center { get { return Screen.FromControl(this).WorkingArea; } }

    void Start(int lvl)
    {
        level = lvl; done = false; swapped = false; noScale = 1f; reaction = null;
        foreach (Btn d in decoys) { Controls.Remove(d); d.Dispose(); }
        decoys.Clear();
        again.Visible = quit.Visible = false;
        yes.Visible = no.Visible = true;
        yes.Text = "Ja"; no.Text = "Nein";
        no.Size = new Size(UI.P(140), UI.P(50));
        yes.Location = new Point(ClientSize.Width / 2 - UI.P(160), UI.P(250));
        no.Location = new Point(ClientSize.Width / 2 + UI.P(20), UI.P(250));
        fx = no.Left; fy = no.Top; fvx = fvy = 0;
        Invalidate();
    }

    void Answer()
    {
        if (done) return;
        if (swapped) { swapped = false; yes.Text = "Ja"; no.Text = "Nein"; }
        reaction = Questions[level].Yes;
        reactionTicks = 110;
        yes.Visible = no.Visible = false;
        foreach (Btn d in decoys) d.Visible = false;
        Synth.Play(Synth.Tones(new double[] { 523, 659, 784 }, 0.09));
        Invalidate();
    }

    void NoClicked()
    {
        // Falls es doch jemand schafft: Der Knopf tut so, als wäre nichts gewesen.
        if (swapped) { Answer(); return; }
        Escape();
        Teleport(no);
    }

    void Escape()
    {
        escapes++;
        taunt = Taunts[R.Next(Taunts.Length)];
        tauntTicks = 70;
        Synth.Play(Boing());
        Invalidate();
    }

    void Teleport(Control c)
    {
        int m = UI.P(16);
        for (int i = 0; i < 30; i++)
        {
            int x = R.Next(m, ClientSize.Width - c.Width - m), y = R.Next(UI.P(150), ClientSize.Height - c.Height - UI.P(40));
            Rectangle r = new Rectangle(x, y, c.Width, c.Height);
            Point mp = PointToClient(Cursor.Position);
            if (!r.IntersectsWith(yes.Bounds) && Dist(r, mp) > UI.P(140)) { c.Location = new Point(x, y); break; }
        }
        fx = no.Left; fy = no.Top;
    }

    static float Dist(Rectangle r, Point p)
    {
        float dx = Math.Max(Math.Max(r.Left - p.X, 0), p.X - r.Right);
        float dy = Math.Max(Math.Max(r.Top - p.Y, 0), p.Y - r.Bottom);
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    void Tick()
    {
        if (tauntTicks > 0 && --tauntTicks == 0) { taunt = null; Invalidate(); }
        if (reaction != null)
        {
            if (--reactionTicks <= 0)
            {
                if (level + 1 < Questions.Length) Start(level + 1);
                else Finish();
            }
            return;
        }
        if (done || !no.Visible) return;
        if (cooldown > 0) cooldown--;
        Point mp = PointToClient(Cursor.Position);
        float d = Dist(no.Bounds, mp);
        float near = UI.P(55);
        string trick = Questions[level].Trick;

        if (trick == "jump" && d < near && cooldown == 0) { Escape(); Teleport(no); cooldown = 8; }
        else if (trick == "flee")
        {
            float cx = no.Left + no.Width / 2f, cy = no.Top + no.Height / 2f;
            if (d < near * 1.6f)
            {
                float dx = cx - mp.X, dy = cy - mp.Y, len = Math.Max(1, (float)Math.Sqrt(dx * dx + dy * dy));
                fvx += dx / len * UI.S * 3.2f; fvy += dy / len * UI.S * 3.2f;
                if (cooldown == 0) { Escape(); cooldown = 60; }
            }
            fvx *= 0.86f; fvy *= 0.86f;
            fx += fvx; fy += fvy;
            int m = UI.P(8);
            if (fx < m || fx > ClientSize.Width - no.Width - m) { fvx = -fvx * 1.4f; fx = Math.Max(m, Math.Min(ClientSize.Width - no.Width - m, fx)); }
            if (fy < UI.P(140) || fy > ClientSize.Height - no.Height - UI.P(36)) { fvy = -fvy * 1.4f; fy = Math.Max(UI.P(140), Math.Min(ClientSize.Height - no.Height - UI.P(36), fy)); }
            // Ecke? Dann quer durchs Fenster springen.
            if (d < UI.P(6)) { Teleport(no); fvx = fvy = 0; }
            no.Location = new Point((int)fx, (int)fy);
        }
        else if (trick == "swap")
        {
            bool over = d < UI.P(8);
            if (over && !swapped) { swapped = true; no.Text = "Ja"; yes.Text = "Nein"; Escape(); taunt = "Huch, vertauscht."; }
            else if (!over && swapped && Dist(yes.Bounds, mp) > UI.P(30)) { swapped = false; no.Text = "Nein"; yes.Text = "Ja"; }
        }
        else if (trick == "shrink" && d < near && cooldown == 0)
        {
            noScale *= 0.72f; cooldown = 12;
            Escape();
            if (noScale < 0.22f)
            {
                no.Visible = false;
                taunt = "Nein ist leider ausverkauft.";
                tauntTicks = 400;
            }
            else
            {
                no.Size = new Size((int)(UI.P(140) * noScale), (int)(UI.P(50) * noScale));
                no.Font = UI.F(Math.Max(5, 13 * noScale), true);
                Teleport(no);
            }
        }
        else if (trick == "window" && d < near * 0.8f && cooldown == 0)
        {
            Rectangle wa = Center;
            int jump = UI.P(260);
            int nx = Left + (mp.X < no.Left + no.Width / 2 ? jump : -jump) + R.Next(-UI.P(60), UI.P(60));
            int ny = Top + R.Next(-UI.P(180), UI.P(180));
            if (nx < wa.Left || nx + Width > wa.Right) nx = wa.Left + R.Next(Math.Max(1, wa.Width - Width));
            if (ny < wa.Top || ny + Height > wa.Bottom) ny = wa.Top + R.Next(Math.Max(1, wa.Height - Height));
            Location = new Point(nx, ny);
            Escape(); taunt = "Das ganze Fenster haut ab!"; cooldown = 20;
        }
        else if (trick == "decoy" && d < near && cooldown == 0 && decoys.Count < 7)
        {
            Btn fake = new Btn("Nein") { Back = no.Back, Size = no.Size, Font = no.Font, Location = no.Location };
            fake.Click += delegate
            {
                taunt = "Haha, das war eine Attrappe.";
                tauntTicks = 80;
                Synth.Play(Boing());
                escapes++;
                Controls.Remove(fake); decoys.Remove(fake); fake.Dispose();
                Invalidate();
            };
            decoys.Add(fake);
            Controls.Add(fake);
            fake.BringToFront();
            Escape(); Teleport(no); cooldown = 10;
        }
        else if (trick == "decoy" && d < near && cooldown == 0) { Escape(); Teleport(no); cooldown = 10; }
    }

    void Finish()
    {
        done = true; reaction = null;
        yes.Visible = no.Visible = false;
        again.Location = new Point(ClientSize.Width / 2 - again.Width - UI.P(8), UI.P(280));
        quit.Location = new Point(ClientSize.Width / 2 + UI.P(8), UI.P(280));
        again.Visible = quit.Visible = true;
        Synth.Play(Synth.Tones(new double[] { 523, 659, 784, 1047, 784, 1047 }, 0.11));
        Invalidate();
    }

    static float[] Boing()
    {
        float[] s = Synth.Buf(0.35);
        double ph = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double t = (double)i / s.Length;
            double f = 140 + 260 * Math.Abs(Math.Sin(t * 14)) * (1 - t);
            ph += f / Synth.Rate;
            s[i] = (float)(Math.Sin(ph * 2 * Math.PI) * Synth.Env(i, s.Length, 0.005, 0.2));
        }
        return s;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; UI.Hq(g);
        float u = UI.S;
        int w = ClientSize.Width;
        using (LinearGradientBrush bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(30, 24, 52), UI.Bg, 90f)) g.FillRectangle(bg, ClientRectangle);

        // Fortschritt als Punkte
        for (int i = 0; i < Questions.Length; i++)
        {
            Color c = i < level || done ? Color.FromArgb(46, 196, 120) : i == level ? Color.FromArgb(255, 210, 80) : UI.Card2;
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, w / 2f - Questions.Length * 11 * u + i * 22 * u, 24 * u, 12 * u, 12 * u);
        }

        string big, small;
        if (done) { big = "Alle Fragen mit Ja beantwortet."; small = "Das ist jetzt verbindlich. Der Nein-Knopf ist dir " + escapes + "-mal entwischt."; }
        else if (reaction != null) { big = reaction; small = ""; }
        else { big = Questions[level].Ask; small = "Frage " + (level + 1) + " von " + Questions.Length; }

        using (Font fb = UI.F(19, true)) UI.Centered(g, big, fb, UI.Text, new RectangleF(30 * u, 56 * u, w - 60 * u, 90 * u));
        using (Font fs = UI.F(10.5f, false)) UI.Centered(g, small, fs, UI.Dim, new RectangleF(30 * u, 146 * u, w - 60 * u, done ? 60 * u : 30 * u));

        if (taunt != null && !done)
            using (Font ft = UI.F(12, true))
                UI.Centered(g, taunt, ft, Color.FromArgb(255, 120, 140), new RectangleF(0, ClientSize.Height - 44 * u, w, 30 * u));
        else if (!done)
            using (Font fh = UI.F(9, false))
                UI.Centered(g, "Esc beendet die App", fh, Color.FromArgb(90, 90, 115), new RectangleF(0, ClientSize.Height - 34 * u, w, 24 * u));
    }
}
