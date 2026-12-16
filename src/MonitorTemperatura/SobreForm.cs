using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MonitorTemperatura
{
    /// <summary>
    /// Dados exibidos na tela "Sobre". Versão, data de compilação, desenvolvedor e links vêm do
    /// próprio .exe (definidos no MonitorTemperatura.csproj), então basta alterar o .csproj e recompilar.
    /// </summary>
    public static class InfoApp
    {
        private static readonly Assembly Exe = typeof(InfoApp).Assembly;

        public static string Produto { get { return Atributo<AssemblyProductAttribute>(a => a.Product, "Monitor de Temperatura"); } }
        public static string Descricao { get { return Atributo<AssemblyDescriptionAttribute>(a => a.Description, string.Empty); } }
        public static string Copyright { get { return Atributo<AssemblyCopyrightAttribute>(a => a.Copyright, string.Empty); } }
        public static string Versao { get { return Exe.GetName().Version.ToString(3); } }
        public static string Desenvolvedor { get { return Metadado("Desenvolvedor", "-"); } }
        public static string GitHubPerfil { get { return Metadado("GitHubPerfil", string.Empty); } }
        public static string GitHubProjeto { get { return Metadado("GitHubProjeto", string.Empty); } }

        /// <summary>Data e hora em que o .exe foi compilado (gravada pelo .csproj).</summary>
        public static DateTime? DataCompilacao
        {
            get
            {
                DateTime d;
                string texto = Metadado("DataCompilacao", string.Empty);
                if (DateTime.TryParseExact(texto, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out d)) return d;
                try { return File.GetLastWriteTime(Exe.Location); } catch { return null; }
            }
        }

        private static string Metadado(string chave, string padrao)
        {
            var m = Exe.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == chave);
            return m != null && !string.IsNullOrEmpty(m.Value) ? m.Value : padrao;
        }

        private static string Atributo<T>(Func<T, string> valor, string padrao) where T : Attribute
        {
            var a = Exe.GetCustomAttribute<T>();
            return a != null && !string.IsNullOrEmpty(valor(a)) ? valor(a) : padrao;
        }

        /// <summary>
        /// Bibliotecas e componentes usados, com a versão lida dos próprios arquivos instalados.
        /// Assim a lista nunca fica desatualizada quando uma DLL é trocada.
        /// </summary>
        public static List<string[]> Bibliotecas()
        {
            var lista = new List<string[]>();
            string pasta = Path.GetDirectoryName(Exe.Location) ?? string.Empty;

            lista.Add(new[] { ".NET Framework", VersaoDotNet(), "Microsoft", "Plataforma de execução (C# 7.3, Windows Forms)" });
            lista.Add(new[] { "System.Windows.Forms.DataVisualization", VersaoDoAssembly(typeof(System.Windows.Forms.DataVisualization.Charting.Chart).Assembly), "Microsoft", "Gráfico de temperaturas" });

            var conhecidas = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "LibreHardwareMonitorLib", new[] { "MPL 2.0", "Leitura dos sensores (CPU, GPU, placa-mãe, discos)" } },
                { "HidSharp", new[] { "Apache 2.0", "Dispositivos USB/HID (dependência da LibreHardwareMonitorLib)" } },
                { "DiskInfoToolkit", new[] { "MPL 2.0", "Informações e temperatura de discos" } },
                { "RAMSPDToolkit-NDD", new[] { "MPL 2.0", "Leitura de memória RAM (dependência)" } },
                { "BlackSharp.Core", new[] { "MPL 2.0", "Utilitários (dependência)" } }
            };

            try
            {
                foreach (string dll in Directory.GetFiles(pasta, "*.dll").OrderBy(f => Path.GetFileName(f).StartsWith("System.") ? 1 : 0).ThenBy(f => f))
                {
                    string nome = Path.GetFileNameWithoutExtension(dll);
                    string[] extra;
                    if (!conhecidas.TryGetValue(nome, out extra))
                        extra = nome.StartsWith("System.") ? new[] { "MIT", "Biblioteca de apoio do .NET (dependência)" } : new[] { "-", "Dependência" };
                    lista.Add(new[] { nome, VersaoDoArquivo(dll), extra[0], extra[1] });
                }
            }
            catch { }

            string pawn = VersaoPawnIO();
            lista.Add(new[] { "Driver PawnIO", pawn, "Código aberto", "Acesso de baixo nível aos sensores (Windows)" });
            return lista;
        }

        private static string VersaoDoArquivo(string arquivo)
        {
            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(arquivo);
                string v = fvi.ProductVersion ?? fvi.FileVersion ?? "-";
                int mais = v.IndexOf('+');            // tira o hash do commit ("0.9.6+3d331e3...")
                return mais > 0 ? v.Substring(0, mais) : v;
            }
            catch { return "-"; }
        }

        private static string VersaoDoAssembly(Assembly a)
        {
            try { return VersaoDoArquivo(a.Location); } catch { return a.GetName().Version.ToString(); }
        }

        private static string VersaoDotNet()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    object r = k != null ? k.GetValue("Release") : null;
                    if (r is int)
                    {
                        int rel = (int)r;
                        if (rel >= 533320) return "4.8.1";
                        if (rel >= 528040) return "4.8";
                        if (rel >= 461808) return "4.7.2";
                        return "4.x (release " + rel + ")";
                    }
                }
            }
            catch { }
            return Environment.Version.ToString();
        }

        private static string VersaoPawnIO()
        {
            try
            {
                foreach (RegistryView vista in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, vista))
                using (RegistryKey un = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                {
                    if (un == null) continue;
                    foreach (string sub in un.GetSubKeyNames())
                    using (RegistryKey k = un.OpenSubKey(sub))
                    {
                        if (k != null && string.Equals(k.GetValue("DisplayName") as string, "PawnIO", StringComparison.OrdinalIgnoreCase))
                            return (k.GetValue("DisplayVersion") as string) ?? "instalado";
                    }
                }
            }
            catch { }
            return "não instalado";
        }

        public static void AbrirLink(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Program.MostrarErro("Não foi possível abrir o link", ex); }
        }
    }

    /// <summary>
    /// Janela "Sobre": nome, versão, data de compilação, desenvolvedor, links do GitHub e bibliotecas usadas.
    /// Layout automático (TableLayoutPanel), como a janela principal, para funcionar em qualquer escala de tela.
    /// </summary>
    public sealed class SobreForm : Form
    {
        private readonly float _fator;
        private readonly ListView _libs;

        public SobreForm()
        {
            using (Graphics g = CreateGraphics()) _fator = g.DpiX / 96f;

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            Text = "Sobre o " + InfoApp.Produto;
            Font = new Font("Segoe UI", 9f);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Px(820), Px(580));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var grade = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                Padding = new Padding(Px(16))
            };
            grade.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grade.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grade.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // cabeçalho
            grade.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // rótulo "Bibliotecas"
            grade.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // lista
            grade.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // botões

            // --- Ícone ---
            var icone = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(Px(64), Px(64)),
                Margin = new Padding(0, 0, Px(16), 0)
            };
            try { icone.Image = new Icon(Icon, 256, 256).ToBitmap(); } catch { }
            grade.Controls.Add(icone, 0, 0);

            // --- Dados do aplicativo ---
            var dados = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0)
            };
            dados.Controls.Add(new Label { Text = InfoApp.Produto, AutoSize = true, Font = new Font("Segoe UI Semibold", 15f), Margin = new Padding(0, 0, 0, Px(2)) });
            if (InfoApp.Descricao.Length > 0)
                dados.Controls.Add(new Label { Text = InfoApp.Descricao, AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(0, 0, 0, Px(8)) });

            DateTime? data = InfoApp.DataCompilacao;
            dados.Controls.Add(Linha("Versão:", InfoApp.Versao));
            dados.Controls.Add(Linha("Data:", data.HasValue ? data.Value.ToString("dd/MM/yyyy HH:mm") : "-"));
            dados.Controls.Add(Linha("Desenvolvedor:", InfoApp.Desenvolvedor));
            if (InfoApp.GitHubPerfil.Length > 0) dados.Controls.Add(LinhaLink("GitHub:", InfoApp.GitHubPerfil));
            if (InfoApp.GitHubProjeto.Length > 0) dados.Controls.Add(LinhaLink("Código-fonte:", InfoApp.GitHubProjeto));
            if (InfoApp.Copyright.Length > 0)
                dados.Controls.Add(new Label { Text = InfoApp.Copyright, AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(0, Px(6), 0, 0) });
            grade.Controls.Add(dados, 1, 0);

            // --- Bibliotecas ---
            var lblLibs = new Label
            {
                Text = "Bibliotecas e componentes utilizados",
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold),
                Margin = new Padding(0, Px(14), 0, Px(4))
            };
            grade.Controls.Add(lblLibs, 0, 1);
            grade.SetColumnSpan(lblLibs, 2);

            _libs = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            _libs.Columns.Add("Biblioteca", Px(270));
            _libs.Columns.Add("Versão", Px(80));
            _libs.Columns.Add("Licença", Px(90));
            _libs.Columns.Add("Função", Px(330));
            foreach (string[] b in InfoApp.Bibliotecas()) _libs.Items.Add(new ListViewItem(b));
            // A coluna "Função" ocupa o espaço que sobra (sem barra de rolagem horizontal)
            _libs.ClientSizeChanged += (s, e) => AjustarUltimaColuna();
            Shown += (s, e) => AjustarUltimaColuna();
            grade.Controls.Add(_libs, 0, 2);
            grade.SetColumnSpan(_libs, 2);

            // --- Botões ---
            var botoes = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, Px(10), 0, 0)
            };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(Px(90), 0) };
            var copiar = new Button { Text = "Copiar informações", AutoSize = true };
            copiar.Click += (s, e) =>
            {
                Clipboard.SetText(TextoCompleto());
                copiar.Text = "Copiado!";
            };
            botoes.Controls.Add(ok);
            botoes.Controls.Add(copiar);
            grade.Controls.Add(botoes, 0, 3);
            grade.SetColumnSpan(botoes, 2);

            Controls.Add(grade);
            AcceptButton = ok;
            CancelButton = ok;
            ResumeLayout(true);
        }

        private Control Linha(string rotulo, string valor)
        {
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Px(1), 0, Px(1)) };
            p.Controls.Add(new Label { Text = rotulo, AutoSize = true, MinimumSize = new Size(Px(100), 0), Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0) });
            p.Controls.Add(new Label { Text = valor, AutoSize = true, Margin = new Padding(0) });
            return p;
        }

        private Control LinhaLink(string rotulo, string url)
        {
            var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Px(1), 0, Px(1)) };
            p.Controls.Add(new Label { Text = rotulo, AutoSize = true, MinimumSize = new Size(Px(100), 0), Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0) });
            var link = new LinkLabel { Text = url.Replace("https://", string.Empty), AutoSize = true, Margin = new Padding(0) };
            link.LinkClicked += (s, e) => InfoApp.AbrirLink(url);
            p.Controls.Add(link);
            return p;
        }

        private string TextoCompleto()
        {
            var sb = new StringBuilder();
            DateTime? data = InfoApp.DataCompilacao;
            sb.AppendLine(InfoApp.Produto + " " + InfoApp.Versao);
            sb.AppendLine("Data: " + (data.HasValue ? data.Value.ToString("dd/MM/yyyy HH:mm") : "-"));
            sb.AppendLine("Desenvolvedor: " + InfoApp.Desenvolvedor);
            if (InfoApp.GitHubPerfil.Length > 0) sb.AppendLine("GitHub: " + InfoApp.GitHubPerfil);
            if (InfoApp.GitHubProjeto.Length > 0) sb.AppendLine("Código-fonte: " + InfoApp.GitHubProjeto);
            sb.AppendLine("Windows: " + Environment.OSVersion.VersionString);
            sb.AppendLine();
            sb.AppendLine("Bibliotecas:");
            foreach (ListViewItem i in _libs.Items)
                sb.AppendLine(string.Format("  {0} {1} ({2})", i.SubItems[0].Text, i.SubItems[1].Text, i.SubItems[2].Text));
            return sb.ToString();
        }

        private void AjustarUltimaColuna()
        {
            int usado = 0;
            for (int i = 0; i < _libs.Columns.Count - 1; i++) usado += _libs.Columns[i].Width;
            _libs.Columns[_libs.Columns.Count - 1].Width = Math.Max(Px(120), _libs.ClientSize.Width - usado);
        }

        private int Px(int valor)
        {
            return (int)Math.Round(valor * _fator);
        }
    }
}
