// =====================================================================
//  Menu BCD : un menu Démarrer simple pour Windows 8
// ---------------------------------------------------------------------
//  - Ouvre un menu avec la liste des programmes installés, une barre
//    de recherche, des raccourcis (Documents, Images...) et les boutons
//    Éteindre / Redémarrer / Fermer la session.
//  - S'ouvre avec la touche Windows (à la place de l'écran à tuiles)
//    ou en cliquant sur l'icône épinglée dans la barre des tâches.
//  - Au démarrage de la session, affiche directement le bureau.
//
//  Ce programme n'utilise pas internet, n'écrit aucun fichier et ne
//  modifie pas Windows. Pour le désinstaller : desinstaller.bat.
//
//  Écrit en C# 5 pour être compilé par le csc.exe fourni avec
//  Windows 8 (.NET Framework 4.5), voir installer.bat.
// =====================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MenuBCD
{
    static class Program
    {
        public const string NomEvenement = @"Local\MenuBCD_Afficher";

        [STAThread]
        static void Main(string[] args)
        {
            bool demarrage = args.Any(a => a.Equals("--demarrage", StringComparison.OrdinalIgnoreCase));

            bool premiereInstance;
            using (var mutex = new Mutex(true, @"Local\MenuBCD_Instance", out premiereInstance))
            {
                if (!premiereInstance)
                {
                    // Le menu tourne déjà : on lui demande simplement de s'afficher.
                    if (!demarrage)
                    {
                        Natif.AllowSetForegroundWindow(-1);
                        try
                        {
                            using (var ev = EventWaitHandle.OpenExisting(NomEvenement))
                                ev.Set();
                        }
                        catch { }
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var menu = new FenetreMenu();
                IntPtr creation = menu.Handle; // crée la fenêtre sans l'afficher

                // Demandes d'affichage venant d'un clic sur l'icône épinglée.
                var evenement = new EventWaitHandle(false, EventResetMode.AutoReset, NomEvenement);
                var attente = new Thread(() =>
                {
                    while (true)
                    {
                        evenement.WaitOne();
                        try { menu.BeginInvoke(new Action(menu.Basculer)); } catch { }
                    }
                });
                attente.IsBackground = true;
                attente.Start();

                // Touche Windows.
                ToucheWindows.Installer(() =>
                {
                    try { menu.BeginInvoke(new Action(menu.Basculer)); } catch { }
                });

                if (demarrage)
                {
                    // Windows 8 ouvre l'écran à tuiles : on bascule sur le bureau.
                    var minuterie = new System.Windows.Forms.Timer();
                    minuterie.Interval = 1500;
                    minuterie.Tick += (s, e) =>
                    {
                        minuterie.Stop();
                        AfficherBureau();
                    };
                    minuterie.Start();
                }
                else
                {
                    menu.BeginInvoke(new Action(menu.Basculer));
                }

                Application.Run(new ApplicationContext());
                ToucheWindows.Desinstaller();
                GC.KeepAlive(mutex);
            }
        }

        static void AfficherBureau()
        {
            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application");
                object shell = Activator.CreateInstance(t);
                t.InvokeMember("ToggleDesktop", BindingFlags.InvokeMethod, null, shell, null);
                Marshal.ReleaseComObject(shell);
            }
            catch { }
        }
    }

    // -----------------------------------------------------------------
    //  Un programme du menu (un raccourci .lnk ou .url).
    // -----------------------------------------------------------------
    class Raccourci
    {
        public string Nom;
        public string Chemin;
        public string Dossier; // "" = à la racine du menu
    }

    // -----------------------------------------------------------------
    //  La fenêtre du menu.
    // -----------------------------------------------------------------
    class FenetreMenu : Form
    {
        static readonly Color CouleurBandeau = Color.FromArgb(31, 58, 95);
        static readonly Color CouleurFond = Color.White;
        static readonly Color CouleurPanneau = Color.FromArgb(238, 242, 247);
        static readonly Color CouleurBordure = Color.FromArgb(150, 160, 175);
        const string GroupeRacine = "Applications";

        readonly TextBox recherche;
        readonly ListView liste;
        readonly ImageList icones;
        readonly Dictionary<string, int> cacheIcones = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        List<Raccourci> programmes = new List<Raccourci>();
        DateTime derniereFermeture = DateTime.MinValue;
        bool dialogueOuvert;

        public FenetreMenu()
        {
            Text = "Menu BCD";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(500, 580);
            BackColor = CouleurFond;
            Font = new Font("Segoe UI", 10f);
            KeyPreview = true;

            // Bandeau du haut
            var bandeau = new Label();
            bandeau.Text = "  Menu BCD";
            bandeau.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            bandeau.ForeColor = Color.White;
            bandeau.BackColor = CouleurBandeau;
            bandeau.TextAlign = ContentAlignment.MiddleLeft;
            bandeau.SetBounds(1, 1, ClientSize.Width - 2, 44);
            Controls.Add(bandeau);

            // Panneau de droite
            const int largeurPanneau = 175;
            int xPanneau = ClientSize.Width - 1 - largeurPanneau;
            var panneau = new Panel();
            panneau.BackColor = CouleurPanneau;
            panneau.SetBounds(xPanneau, 45, largeurPanneau, ClientSize.Height - 46);
            Controls.Add(panneau);

            int y = 10;
            AjouterBouton(panneau, "Documents", ref y, () => Ouvrir(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), null));
            AjouterBouton(panneau, "Images", ref y, () => Ouvrir(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), null));
            AjouterBouton(panneau, "Ordinateur", ref y, () => Ouvrir("explorer.exe", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
            AjouterBouton(panneau, "Panneau de configuration", ref y, () => Ouvrir("control.exe", null));

            y = panneau.Height - 3 * 42 - 10;
            AjouterBouton(panneau, "Fermer la session", ref y, () => Confirmer("Fermer la session ?", "/l"));
            AjouterBouton(panneau, "Redémarrer", ref y, () => Confirmer("Redémarrer l'ordinateur ?", "/r /t 0"));
            AjouterBouton(panneau, "Éteindre", ref y, () => Confirmer("Éteindre l'ordinateur ?", "/s /t 0"));

            // Recherche
            recherche = new TextBox();
            recherche.SetBounds(12, 56, xPanneau - 24, 28);
            recherche.TextChanged += (s, e) => Remplir();
            recherche.KeyDown += RechercheTouche;
            Controls.Add(recherche);
            Natif.SendMessage(recherche.Handle, 0x1501 /* EM_SETCUEBANNER */, (IntPtr)1, "Rechercher un programme...");

            // Liste des programmes
            icones = new ImageList();
            icones.ColorDepth = ColorDepth.Depth32Bit;
            icones.ImageSize = new Size(24, 24);

            liste = new ListView();
            liste.SetBounds(1, 94, xPanneau - 1, ClientSize.Height - 95);
            liste.BorderStyle = BorderStyle.None;
            liste.View = View.Details;
            liste.HeaderStyle = ColumnHeaderStyle.None;
            liste.FullRowSelect = true;
            liste.MultiSelect = false;
            liste.HideSelection = false;
            liste.SmallImageList = icones;
            liste.Columns.Add("Nom", liste.Width - SystemInformation.VerticalScrollBarWidth - 4);
            liste.MouseClick += (s, e) =>
            {
                var element = liste.GetItemAt(e.X, e.Y);
                if (element != null) Lancer((Raccourci)element.Tag);
            };
            liste.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && liste.SelectedItems.Count > 0)
                {
                    e.Handled = true;
                    Lancer((Raccourci)liste.SelectedItems[0].Tag);
                }
            };
            Controls.Add(liste);
        }

        void AjouterBouton(Panel panneau, string texte, ref int y, Action action)
        {
            var b = new Button();
            b.Text = "   " + texte;
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(205, 218, 235);
            b.BackColor = CouleurPanneau;
            b.TabStop = false;
            b.SetBounds(6, y, panneau.Width - 12, 38);
            b.Click += (s, e) => action();
            panneau.Controls.Add(b);
            y += 42;
        }

        // ---------------- Affichage / masquage ----------------

        public void Basculer()
        {
            if (Visible) { Masquer(); return; }
            // Un clic sur l'icône épinglée ferme d'abord le menu (perte du focus) :
            // on évite qu'il se rouvre aussitôt.
            if ((DateTime.Now - derniereFermeture).TotalMilliseconds < 400) return;
            Afficher();
        }

        void Afficher()
        {
            programmes = ChargerProgrammes();
            Rectangle zone = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(zone.Left + 4, zone.Bottom - Height - 4);
            recherche.Text = "";
            Remplir();
            Show();
            Natif.PremierPlan(Handle);
            Activate();
            recherche.Focus();
        }

        void Masquer()
        {
            if (!Visible) return;
            Hide();
            derniereFermeture = DateTime.Now;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!dialogueOuvert) Masquer();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { e.Handled = true; Masquer(); return; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(CouleurBordure))
                e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // On ne ferme jamais vraiment le menu, on le cache.
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Masquer(); }
            base.OnFormClosing(e);
        }

        // ---------------- Liste et recherche ----------------

        void RechercheTouche(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down && liste.Items.Count > 0)
            {
                e.Handled = true;
                liste.Focus();
                if (liste.SelectedItems.Count == 0) liste.Items[0].Selected = true;
                liste.Items[liste.SelectedIndices[0]].Focused = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (liste.SelectedItems.Count > 0) Lancer((Raccourci)liste.SelectedItems[0].Tag);
                else if (liste.Items.Count > 0) Lancer((Raccourci)liste.Items[0].Tag);
            }
        }

        void Remplir()
        {
            string filtre = recherche.Text.Trim();
            CompareInfo comparaison = CultureInfo.CurrentCulture.CompareInfo;
            const CompareOptions options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

            liste.BeginUpdate();
            liste.Items.Clear();
            liste.Groups.Clear();

            if (filtre.Length == 0)
            {
                // Sans recherche : programmes classés par dossier.
                var groupes = programmes
                    .GroupBy(p => p.Dossier)
                    .OrderBy(g => g.Key.Length == 0 ? 0 : 1)
                    .ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase);
                foreach (var g in groupes)
                {
                    var groupe = new ListViewGroup(g.Key.Length == 0 ? GroupeRacine : g.Key);
                    liste.Groups.Add(groupe);
                    foreach (var p in g.OrderBy(p => p.Nom, StringComparer.CurrentCultureIgnoreCase))
                        AjouterElement(p, groupe);
                }
            }
            else
            {
                // Avec recherche : liste simple, sans tenir compte des accents ni des majuscules.
                foreach (var p in programmes
                    .Where(p => comparaison.IndexOf(p.Nom, filtre, options) >= 0)
                    .OrderBy(p => comparaison.IsPrefix(p.Nom, filtre, options) ? 0 : 1)
                    .ThenBy(p => p.Nom, StringComparer.CurrentCultureIgnoreCase))
                    AjouterElement(p, null);
                if (liste.Items.Count > 0) liste.Items[0].Selected = true;
            }

            liste.EndUpdate();
        }

        void AjouterElement(Raccourci p, ListViewGroup groupe)
        {
            var element = new ListViewItem(p.Nom, IndiceIcone(p.Chemin));
            element.Tag = p;
            if (groupe != null) element.Group = groupe;
            liste.Items.Add(element);
        }

        int IndiceIcone(string chemin)
        {
            int indice;
            if (cacheIcones.TryGetValue(chemin, out indice)) return indice;
            indice = -1;
            Icon icone = Natif.IconeFichier(chemin);
            if (icone != null)
            {
                using (icone)
                using (Bitmap image = icone.ToBitmap())
                {
                    icones.Images.Add(image);
                    indice = icones.Images.Count - 1;
                }
            }
            cacheIcones[chemin] = indice;
            return indice;
        }

        static List<Raccourci> ChargerProgrammes()
        {
            var trouves = new Dictionary<string, Raccourci>(StringComparer.OrdinalIgnoreCase);
            string[] racines =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs)
            };
            foreach (string racine in racines)
            {
                if (string.IsNullOrEmpty(racine) || !Directory.Exists(racine)) continue;
                Parcourir(racine, racine, trouves);
            }
            return trouves.Values.ToList();
        }

        static void Parcourir(string racine, string dossier, Dictionary<string, Raccourci> trouves)
        {
            string[] fichiers, sousDossiers;
            try
            {
                fichiers = Directory.GetFiles(dossier);
                sousDossiers = Directory.GetDirectories(dossier);
            }
            catch { return; } // dossier inaccessible : on l'ignore

            string relatif = dossier.Length > racine.Length ? dossier.Substring(racine.Length).Trim('\\') : "";
            foreach (string f in fichiers)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".lnk" && ext != ".url") continue;
                string nom = Path.GetFileNameWithoutExtension(f);
                string bas = nom.ToLowerInvariant();
                if (bas.Contains("uninstall") || bas.Contains("désinstall") || bas.Contains("desinstall")) continue;
                string cle = relatif + "\\" + nom;
                if (!trouves.ContainsKey(cle))
                    trouves[cle] = new Raccourci { Nom = nom, Chemin = f, Dossier = relatif };
            }
            foreach (string d in sousDossiers) Parcourir(racine, d, trouves);
        }

        // ---------------- Actions ----------------

        void Lancer(Raccourci p)
        {
            Masquer();
            Ouvrir(p.Chemin, null);
        }

        void Ouvrir(string cible, string arguments)
        {
            Masquer();
            try
            {
                var info = new ProcessStartInfo(cible);
                if (arguments != null) info.Arguments = arguments;
                info.UseShellExecute = true;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Impossible d'ouvrir :\n" + cible + "\n\n" + ex.Message,
                    "Menu BCD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void Confirmer(string question, string argumentsShutdown)
        {
            dialogueOuvert = true;
            DialogResult reponse = MessageBox.Show(this, question, "Menu BCD",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            dialogueOuvert = false;
            Masquer();
            if (reponse != DialogResult.Yes) return;
            try
            {
                var info = new ProcessStartInfo("shutdown.exe", argumentsShutdown);
                info.CreateNoWindow = true;
                info.UseShellExecute = false;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Menu BCD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    // -----------------------------------------------------------------
    //  Interception de la touche Windows seule.
    //  Les raccourcis Windows+E, Windows+D, Windows+L... continuent de
    //  fonctionner normalement : seul un appui « seul » ouvre le menu.
    // -----------------------------------------------------------------
    static class ToucheWindows
    {
        const int WH_KEYBOARD_LL = 13;
        const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
        const int LLKHF_INJECTED = 0x10;
        const byte VK_LWIN = 0x5B, VK_RWIN = 0x5C;
        const byte VK_MASQUE = 0xE8; // touche « vide », non attribuée
        const uint KEYEVENTF_EXTENDEDKEY = 0x1, KEYEVENTF_KEYUP = 0x2;

        static readonly Natif.HookProc rappel = Rappel; // gardé en mémoire volontairement
        static IntPtr crochet = IntPtr.Zero;
        static bool winEnfoncee, autreTouche;
        static Action action;

        public static void Installer(Action quandAppuiSeul)
        {
            action = quandAppuiSeul;
            using (Process p = Process.GetCurrentProcess())
            using (ProcessModule m = p.MainModule)
                crochet = Natif.SetWindowsHookEx(WH_KEYBOARD_LL, rappel, Natif.GetModuleHandle(m.ModuleName), 0);
        }

        public static void Desinstaller()
        {
            if (crochet != IntPtr.Zero) Natif.UnhookWindowsHookEx(crochet);
            crochet = IntPtr.Zero;
        }

        static IntPtr Rappel(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int vk = Marshal.ReadInt32(lParam);
                int drapeaux = Marshal.ReadInt32(lParam, 8);
                int message = wParam.ToInt32();
                bool appui = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
                bool relache = message == WM_KEYUP || message == WM_SYSKEYUP;

                if ((drapeaux & LLKHF_INJECTED) == 0)
                {
                    if (vk == VK_LWIN || vk == VK_RWIN)
                    {
                        if (appui && !winEnfoncee)
                        {
                            winEnfoncee = true;
                            autreTouche = false;
                        }
                        else if (relache)
                        {
                            winEnfoncee = false;
                            if (!autreTouche)
                            {
                                // On « masque » l'appui pour que Windows n'ouvre pas
                                // l'écran à tuiles, puis on relâche la touche Windows.
                                Natif.keybd_event(VK_MASQUE, 0, 0, UIntPtr.Zero);
                                Natif.keybd_event(VK_MASQUE, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                                Natif.keybd_event((byte)vk, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
                                if (action != null) action();
                                return (IntPtr)1;
                            }
                        }
                    }
                    else if (appui && winEnfoncee)
                    {
                        autreTouche = true;
                    }
                }
            }
            return Natif.CallNextHookEx(crochet, nCode, wParam, lParam);
        }
    }

    // -----------------------------------------------------------------
    //  Fonctions de Windows utilisées (user32, shell32, kernel32).
    // -----------------------------------------------------------------
    static class Natif
    {
        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int dwProcessId);
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")]
        static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr hIcon);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        // Icône d'un fichier (sans la petite flèche des raccourcis).
        public static Icon IconeFichier(string chemin)
        {
            const uint SHGFI_ICON = 0x100, SHGFI_LARGEICON = 0x0;
            var info = new SHFILEINFO();
            try
            {
                SHGetFileInfo(chemin, 0, ref info, (uint)Marshal.SizeOf(info), SHGFI_ICON | SHGFI_LARGEICON);
                if (info.hIcon == IntPtr.Zero) return null;
                Icon copie = (Icon)Icon.FromHandle(info.hIcon).Clone();
                DestroyIcon(info.hIcon);
                return copie;
            }
            catch { return null; }
        }

        // Windows empêche parfois une fenêtre de passer au premier plan :
        // on s'attache brièvement à la fenêtre active pour y parvenir.
        public static void PremierPlan(IntPtr fenetre)
        {
            IntPtr active = GetForegroundWindow();
            uint pid;
            uint threadActif = GetWindowThreadProcessId(active, out pid);
            uint monThread = GetCurrentThreadId();
            if (threadActif != 0 && threadActif != monThread)
            {
                AttachThreadInput(monThread, threadActif, true);
                SetForegroundWindow(fenetre);
                AttachThreadInput(monThread, threadActif, false);
            }
            else
            {
                SetForegroundWindow(fenetre);
            }
        }
    }
}
