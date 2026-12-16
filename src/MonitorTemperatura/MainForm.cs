using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace MonitorTemperatura
{
    /// <summary>
    /// Janela principal:
    ///   - cartões grandes para processadores e placas de vídeo;
    ///   - cartões compactos para placa-mãe e discos;
    ///   - alertas, intervalo de atualização, período do gráfico e demais opções;
    ///   - gráfico (10 min, 30 min ou 1 h) e tabela com todos os sensores.
    ///
    /// Layout: painéis automáticos (TableLayoutPanel / FlowLayoutPanel com AutoSize), sem coordenadas fixas,
    /// para funcionar em qualquer escala de tela. Os poucos tamanhos fixos passam por Px() (96 DPI → DPI real).
    /// </summary>
    public sealed class MainForm : Form
    {
        public event EventHandler Minimizou;
        public event EventHandler IntervaloAlterado;

        private readonly Configuracao _cfg;
        private readonly float _fator;   // 1.0 = 100%, 1.5 = 150%...

        private readonly TableLayoutPanel _tblPrincipais;    // CPU e GPU
        private readonly TableLayoutPanel _tblSecundarios;   // placa-mãe e discos
        private readonly Dictionary<string, Cartao> _cartoes = new Dictionary<string, Cartao>();
        private string _assinaturaDispositivos = string.Empty;

        private readonly CheckBox _chkCsv;
        private readonly CheckBox _chkTopo;
        private readonly CheckBox _chkAuto;
        private readonly CheckBox _chkSecundarios;
        private readonly ComboBox _cmbIntervalo;
        private readonly ComboBox _cmbPeriodo;
        private readonly Chart _grafico;
        private readonly ChartArea _area;
        private readonly Title _tituloGrafico;
        private readonly StripLine _linhaCpu;
        private readonly StripLine _linhaGpu;
        private readonly ListView _tabela;
        private readonly ToolStripStatusLabel _status;

        private readonly Dictionary<string, Series> _series = new Dictionary<string, Series>();
        private readonly Dictionary<string, TipoDispositivo> _tipoDaSerie = new Dictionary<string, TipoDispositivo>();
        private readonly Dictionary<string, KeyValuePair<double, DateTime>> _maxSessao = new Dictionary<string, KeyValuePair<double, DateTime>>();
        private bool _carregando = true;

        public MainForm(Configuracao cfg)
        {
            _cfg = cfg;
            _fator = FatorDeEscala();

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;   // a escala é feita pelos painéis automáticos + Px()
            Text = "Monitor de Temperatura";
            Font = new Font("Segoe UI", 9f);
            BackColor = Color.White;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle tela = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(Px(1000), tela.Width), Math.Min(Px(820), tela.Height));
            MinimumSize = new Size(Math.Min(Px(760), tela.Width), Math.Min(Px(560), tela.Height));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // --- Cartões (montados na primeira leitura) ---
            _tblPrincipais = NovaGradeDeCartoes();
            _tblSecundarios = NovaGradeDeCartoes();
            _tblSecundarios.Padding = new Padding(Px(4), 0, Px(4), 0);

            // --- Opções: linha 1 = alertas; linha 2 = exibição ---
            var opcoes = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Padding = new Padding(Px(8), Px(4), Px(8), Px(2))
            };
            var lblAlertas = NovoRotulo("Alertar acima de (°C):");
            lblAlertas.Font = new Font(Font, FontStyle.Bold);
            opcoes.Controls.Add(lblAlertas);
            AdicionarLimite(opcoes, "CPU", cfg.LimiteCpu, v => { _cfg.LimiteCpu = v; _linhaCpu.IntervalOffset = v; });
            AdicionarLimite(opcoes, "GPU", cfg.LimiteGpu, v => { _cfg.LimiteGpu = v; _linhaGpu.IntervalOffset = v; });
            AdicionarLimite(opcoes, "Placa-mãe", cfg.LimitePlacaMae, v => _cfg.LimitePlacaMae = v);
            Control ultimoLimite = AdicionarLimite(opcoes, "Disco", cfg.LimiteDisco, v => _cfg.LimiteDisco = v);
            opcoes.SetFlowBreak(ultimoLimite, true);

            opcoes.Controls.Add(NovoRotulo("Atualizar a cada:"));
            _cmbIntervalo = NovaLista(Configuracao.IntervalosPermitidos.Select(s => s + " s").ToArray(),
                Array.IndexOf(Configuracao.IntervalosPermitidos, cfg.IntervaloSeg), "30 s");
            opcoes.Controls.Add(_cmbIntervalo);
            opcoes.Controls.Add(NovoRotulo("Gráfico:"));
            _cmbPeriodo = NovaLista(Configuracao.PeriodosPermitidos.Select(TextoPeriodo).ToArray(),
                Array.IndexOf(Configuracao.PeriodosPermitidos, cfg.PeriodoGraficoMin), "30 min");
            opcoes.Controls.Add(_cmbPeriodo);
            _chkSecundarios = NovaOpcao("Placa-mãe e discos no gráfico", cfg.SecundariosNoGrafico);
            _chkCsv = NovaOpcao("Gravar histórico em CSV", cfg.GravarCsv);
            _chkTopo = NovaOpcao("Sempre visível", cfg.SempreVisivel);
            _chkAuto = NovaOpcao("Iniciar com o Windows (minimizado)", InicioAutomatico.Existe());
            opcoes.Controls.AddRange(new Control[] { _chkSecundarios, _chkCsv, _chkTopo, _chkAuto });
            TopMost = cfg.SempreVisivel;

            // --- Gráfico ---
            _grafico = new Chart { Dock = DockStyle.Top, Height = Px(240), BackColor = Color.White };
            _area = new ChartArea("area");
            _area.AxisX.MajorGrid.LineColor = Color.Gainsboro;
            _area.AxisX.IntervalAutoMode = IntervalAutoMode.VariableCount;
            _area.AxisY.MajorGrid.LineColor = Color.Gainsboro;
            _area.AxisY.Minimum = 20;
            _area.AxisY.Maximum = 100;
            _area.AxisY.Interval = 10;
            _area.AxisY.Title = "°C";
            _area.AxisY.TextOrientation = TextOrientation.Horizontal;
            _grafico.ChartAreas.Add(_area);
            _tituloGrafico = new Title { ForeColor = Color.DimGray };
            _grafico.Titles.Add(_tituloGrafico);
            _grafico.Legends.Add(new Legend("legenda") { Docking = Docking.Bottom, Alignment = StringAlignment.Center });
            _linhaCpu = NovaLinhaLimite(cfg.LimiteCpu, Cores.SerieCpu);
            _linhaGpu = NovaLinhaLimite(cfg.LimiteGpu, Cores.SerieGpu);
            _area.AxisY.StripLines.Add(_linhaCpu);
            _area.AxisY.StripLines.Add(_linhaGpu);
            AplicarPeriodo();

            // --- Tabela ---
            _tabela = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
            _tabela.Columns.Add("Sensor", Px(200));
            _tabela.Columns.Add("Atual", Px(85));
            _tabela.Columns.Add("Mínima", Px(85));
            _tabela.Columns.Add("Máxima", Px(85));
            _tabela.Columns.Add("Dispositivo", Px(340));
            AtivarDoubleBuffer(_tabela);

            // --- Status ---
            var barra = new StatusStrip();
            _status = new ToolStripStatusLabel("Iniciando...") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            barra.Items.Add(_status);

            // A ordem importa para o Dock: o último adicionado é encaixado primeiro (em cima)
            Controls.AddRange(new Control[] { _tabela, _grafico, opcoes, _tblSecundarios, _tblPrincipais, barra });

            // --- Menu (adicionado por último para ficar no topo da janela) ---
            var menu = new MenuStrip { BackColor = Color.White };
            var mnuAjuda = new ToolStripMenuItem("A&juda");
            mnuAjuda.DropDownItems.Add("Página do projeto no &GitHub", null, (s, e) => InfoApp.AbrirLink(InfoApp.GitHubProjeto));
            mnuAjuda.DropDownItems.Add("&Baixar a versão mais recente", null, (s, e) => InfoApp.AbrirLink(InfoApp.GitHubProjeto + "/releases/latest"));
            mnuAjuda.DropDownItems.Add(new ToolStripSeparator());
            mnuAjuda.DropDownItems.Add("&Sobre o Monitor de Temperatura...", null, (s, e) => MostrarSobre());
            menu.Items.Add(mnuAjuda);
            MainMenuStrip = menu;
            Controls.Add(menu);

            // --- Eventos ---
            _cmbIntervalo.SelectedIndexChanged += (s, e) =>
            {
                _cfg.IntervaloSeg = Configuracao.IntervalosPermitidos[_cmbIntervalo.SelectedIndex];
                SalvarCfg();
                if (!_carregando && IntervaloAlterado != null) IntervaloAlterado(this, EventArgs.Empty);
            };
            _cmbPeriodo.SelectedIndexChanged += (s, e) =>
            {
                _cfg.PeriodoGraficoMin = Configuracao.PeriodosPermitidos[_cmbPeriodo.SelectedIndex];
                SalvarCfg();
                AplicarPeriodo();
            };
            _chkSecundarios.CheckedChanged += (s, e) =>
            {
                _cfg.SecundariosNoGrafico = _chkSecundarios.Checked;
                SalvarCfg();
                foreach (KeyValuePair<string, Series> par in _series) AplicarVisibilidade(par.Key, par.Value);
            };
            _chkCsv.CheckedChanged += (s, e) => { _cfg.GravarCsv = _chkCsv.Checked; SalvarCfg(); };
            _chkTopo.CheckedChanged += (s, e) => { _cfg.SempreVisivel = _chkTopo.Checked; TopMost = _chkTopo.Checked; SalvarCfg(); };
            _chkAuto.CheckedChanged += AoMudarInicioAutomatico;
            Resize += (s, e) =>
            {
                if (WindowState == FormWindowState.Minimized)
                {
                    Hide();
                    if (Minimizou != null) Minimizou(this, EventArgs.Empty);
                }
            };

            ResumeLayout(true);
            _carregando = false;
        }

        // ------------------------------------------------------------------
        // Atualização da tela
        // ------------------------------------------------------------------
        public void Exibir(Leitura leitura)
        {
            string assinatura = string.Join("|", leitura.Dispositivos.Select(d => d.HwId));
            if (assinatura != _assinaturaDispositivos)
            {
                _assinaturaDispositivos = assinatura;
                MontarCartoes(leitura.Dispositivos);
            }

            foreach (Dispositivo d in leitura.Dispositivos)
            {
                Cartao cartao;
                if (_cartoes.TryGetValue(d.HwId, out cartao))
                    cartao.Atualizar(d, _cfg, RegistrarMaximo(d, leitura.Momento));
            }

            if (leitura.Dispositivos.Count == 0)
            {
                _status.Text = "Nenhum dispositivo compatível foi encontrado.";
                return;
            }
            if (leitura.Temperaturas.Count == 0)
            {
                _status.Text = "Nenhum sensor de temperatura encontrado. Verifique se o driver PawnIO está instalado.";
                return;
            }

            AtualizarGrafico(leitura);
            AtualizarTabela(leitura);

            _status.Text = string.Format("Última leitura: {0:HH:mm:ss}   •   {1} dispositivo(s), {2} sensores de temperatura   •   atualiza a cada {3} s",
                leitura.Momento, leitura.Dispositivos.Count, leitura.Temperaturas.Count, _cfg.IntervaloSeg);
        }

        /// <summary>Abre a janela "Sobre" (menu Ajuda e menu do ícone da bandeja).</summary>
        public void MostrarSobre()
        {
            using (var sobre = new SobreForm())
            {
                sobre.TopMost = TopMost;
                if (Visible) sobre.ShowDialog(this);
                else { sobre.StartPosition = FormStartPosition.CenterScreen; sobre.ShowDialog(); }
            }
        }
        public void MostrarStatus(string texto)
        {
            _status.Text = texto;
        }

        /// <summary>
        /// Uma linha por dispositivo. O gráfico guarda sempre 1 hora de pontos (o maior período),
        /// e o período escolhido só muda a janela de tempo exibida - trocar de 10 min para 1 h é instantâneo.
        /// </summary>
        private void AtualizarGrafico(Leitura leitura)
        {
            double limiteAntigo = leitura.Momento.AddMinutes(-Configuracao.PeriodoMaximoMin).ToOADate();
            double maior = 0;

            foreach (Dispositivo d in leitura.Dispositivos)
            {
                if (!d.Principal.HasValue) continue;
                double t = d.Principal.Value;

                Series serie;
                if (!_series.TryGetValue(d.HwId, out serie))
                {
                    string nome = d.Rotulo + ": " + d.Nome;
                    if (_grafico.Series.FindByName(nome) != null) nome += " (" + d.HwId + ")";
                    serie = new Series(nome)
                    {
                        ChartType = SeriesChartType.Line,
                        XValueType = ChartValueType.DateTime,
                        BorderWidth = d.EhCpuOuGpu ? 2 : 1,
                        Color = Cores.DaSerie(d.Tipo, d.Ordem)
                    };
                    _grafico.Series.Add(serie);
                    _series[d.HwId] = serie;
                    _tipoDaSerie[d.HwId] = d.Tipo;
                    AplicarVisibilidade(d.HwId, serie);
                }
                serie.Points.AddXY(leitura.Momento, t);
                while (serie.Points.Count > 0 && serie.Points[0].XValue < limiteAntigo) serie.Points.RemoveAt(0);

                if (serie.Enabled && t > maior) maior = t;
            }

            if (maior > _area.AxisY.Maximum - 5)
                _area.AxisY.Maximum = Math.Ceiling((maior + 10) / 10) * 10;

            _area.AxisX.Minimum = leitura.Momento.AddMinutes(-_cfg.PeriodoGraficoMin).ToOADate();
            _area.AxisX.Maximum = leitura.Momento.ToOADate();
            _area.RecalculateAxesScale();
        }

        private void AplicarVisibilidade(string hwId, Series serie)
        {
            TipoDispositivo tipo;
            bool secundario = _tipoDaSerie.TryGetValue(hwId, out tipo) &&
                              (tipo == TipoDispositivo.PlacaMae || tipo == TipoDispositivo.Disco);
            serie.Enabled = !secundario || _cfg.SecundariosNoGrafico;
            serie.IsVisibleInLegend = serie.Enabled;
        }

        private void AplicarPeriodo()
        {
            int min = _cfg.PeriodoGraficoMin;
            _tituloGrafico.Text = (min >= 60 ? "Última hora" : "Últimos " + min + " minutos") + "  (linhas tracejadas = limites de CPU e GPU)";
            _area.AxisX.LabelStyle.Format = min <= 10 ? "HH:mm:ss" : "HH:mm";
            DateTime agora = DateTime.Now;
            _area.AxisX.Minimum = agora.AddMinutes(-min).ToOADate();
            _area.AxisX.Maximum = agora.ToOADate();
        }

        private void AtualizarTabela(Leitura leitura)
        {
            Dictionary<string, string> rotulos = leitura.Dispositivos.ToDictionary(d => d.HwId, d => d.Rotulo);
            _tabela.BeginUpdate();
            _tabela.Items.Clear();
            foreach (SensorTemperatura s in leitura.Temperaturas)
            {
                var item = new ListViewItem(s.Nome);
                item.SubItems.Add(string.Format("{0:N1} °C", s.Atual));
                item.SubItems.Add(string.Format("{0:N1} °C", s.Minima));
                item.SubItems.Add(string.Format("{0:N1} °C", s.Maxima));
                string rotulo;
                if (!rotulos.TryGetValue(s.HwId, out rotulo)) rotulo = Textos.Curto(s.Tipo);
                item.SubItems.Add(rotulo + " - " + s.Dispositivo);
                item.ForeColor = Cores.DoNivel(Cores.Nivel(s.Atual, _cfg.Limite(s.Tipo)));
                _tabela.Items.Add(item);
            }
            _tabela.EndUpdate();
        }

        /// <summary>CPU e GPU em cartões grandes (até 2 por linha); placa-mãe e discos em cartões compactos (até 4 por linha).</summary>
        private void MontarCartoes(List<Dispositivo> dispositivos)
        {
            foreach (Control c in _tblPrincipais.Controls.Cast<Control>().Concat(_tblSecundarios.Controls.Cast<Control>()).ToList())
                c.Dispose();
            _cartoes.Clear();

            List<Dispositivo> principais = dispositivos.Where(d => d.EhCpuOuGpu).ToList();
            List<Dispositivo> secundarios = dispositivos.Where(d => !d.EhCpuOuGpu).ToList();
            PreencherGrade(_tblPrincipais, principais, 2, false);
            PreencherGrade(_tblSecundarios, secundarios, 4, true);
        }

        private void PreencherGrade(TableLayoutPanel grade, List<Dispositivo> lista, int maxColunas, bool compacto)
        {
            grade.SuspendLayout();
            grade.Controls.Clear();
            grade.ColumnStyles.Clear();
            grade.RowStyles.Clear();
            grade.Visible = lista.Count > 0;
            int colunas = Math.Max(1, Math.Min(maxColunas, lista.Count));
            int linhas = Math.Max(1, (lista.Count + colunas - 1) / colunas);
            grade.ColumnCount = colunas;
            grade.RowCount = linhas;
            for (int c = 0; c < colunas; c++) grade.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / colunas));
            for (int r = 0; r < linhas; r++) grade.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            for (int i = 0; i < lista.Count; i++)
            {
                Dispositivo d = lista[i];
                string titulo = Textos.Titulo(d.Tipo);
                if (d.TotalDoTipo > 1) titulo += " " + d.Ordem;
                if (!string.IsNullOrEmpty(d.Fabricante)) titulo += "  ·  " + d.Fabricante.ToUpperInvariant();
                var cartao = new Cartao(titulo, Cores.DaSerie(d.Tipo, d.Ordem), _fator, compacto);
                _cartoes[d.HwId] = cartao;
                grade.Controls.Add(cartao.Painel, i % colunas, i / colunas);
            }
            grade.ResumeLayout(true);
        }

        private KeyValuePair<double, DateTime>? RegistrarMaximo(Dispositivo d, DateTime agora)
        {
            if (d == null || !d.Principal.HasValue) return null;
            KeyValuePair<double, DateTime> atual;
            if (!_maxSessao.TryGetValue(d.HwId, out atual) || d.Principal.Value > atual.Key)
            {
                atual = new KeyValuePair<double, DateTime>(d.Principal.Value, agora);
                _maxSessao[d.HwId] = atual;
            }
            return atual;
        }

        // ------------------------------------------------------------------
        // Opções
        // ------------------------------------------------------------------
        private void AoMudarInicioAutomatico(object sender, EventArgs e)
        {
            if (_carregando) return;
            bool ok;
            if (_chkAuto.Checked) ok = InicioAutomatico.Ativar(Application.ExecutablePath);
            else { InicioAutomatico.Desativar(); ok = !InicioAutomatico.Existe(); }

            if (ok)
            {
                _status.Text = _chkAuto.Checked
                    ? "Pronto: o monitor vai abrir minimizado ao lado do relógio quando você entrar no Windows."
                    : "Início automático desativado.";
            }
            else
            {
                _carregando = true;
                _chkAuto.Checked = !_chkAuto.Checked;
                _carregando = false;
                MessageBox.Show("Não consegui alterar o início automático.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SalvarCfg()
        {
            if (!_carregando) _cfg.Salvar();
        }

        // ------------------------------------------------------------------
        // Escala e auxiliares de construção
        // ------------------------------------------------------------------
        private static float FatorDeEscala()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                return g.DpiX / 96f;
        }

        /// <summary>Converte pixels a 96 DPI (100%) para a escala da tela.</summary>
        private int Px(int valor)
        {
            return (int)Math.Round(valor * _fator);
        }

        private static string TextoPeriodo(int minutos)
        {
            return minutos >= 60 ? (minutos / 60) + " hora" + (minutos >= 120 ? "s" : "") : minutos + " min";
        }

        private TableLayoutPanel NovaGradeDeCartoes()
        {
            return new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(Px(4), Px(4), Px(4), 0)
            };
        }

        private static Label NovoRotulo(string texto)
        {
            // Margem superior para alinhar o texto com o centro dos campos
            return new Label { Text = texto, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 2, 3) };
        }

        private Control AdicionarLimite(FlowLayoutPanel painel, string rotulo, int valor, Action<int> aoMudar)
        {
            painel.Controls.Add(NovoRotulo(rotulo));
            var n = new NumericUpDown
            {
                Minimum = 30,
                Maximum = 110,
                Value = Math.Min(Math.Max(valor, 30), 110),
                TextAlign = HorizontalAlignment.Center,
                Margin = new Padding(0, 3, Px(12), 3)
            };
            n.Width = TextRenderer.MeasureText("8888", Font).Width + SystemInformation.VerticalScrollBarWidth + Px(10);
            n.ValueChanged += (s, e) => { aoMudar((int)n.Value); _grafico.Invalidate(); SalvarCfg(); };
            painel.Controls.Add(n);
            return n;
        }

        private ComboBox NovaLista(string[] itens, int selecionado, string maiorTexto)
        {
            var cmb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 3, Px(12), 3) };
            cmb.Items.AddRange(itens);
            cmb.SelectedIndex = selecionado >= 0 ? selecionado : 0;
            cmb.Width = TextRenderer.MeasureText(maiorTexto + "WW", Font).Width + SystemInformation.VerticalScrollBarWidth;
            return cmb;
        }

        private CheckBox NovaOpcao(string texto, bool marcado)
        {
            return new CheckBox { Text = texto, AutoSize = true, Checked = marcado, Margin = new Padding(3, 5, Px(12), 3) };
        }

        private static StripLine NovaLinhaLimite(double valor, Color cor)
        {
            return new StripLine
            {
                IntervalOffset = valor,
                StripWidth = 0,
                BorderColor = cor,
                BorderWidth = 2,
                BorderDashStyle = ChartDashStyle.Dash
            };
        }

        private static void AtivarDoubleBuffer(Control c)
        {
            PropertyInfo p = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance);
            if (p != null) p.SetValue(c, true, null);
        }

        // ------------------------------------------------------------------
        // Cartão de um dispositivo
        //   Grande (CPU/GPU)                       Compacto (placa-mãe/discos)
        //   | PROCESSADOR · INTEL                  | DISCO 2
        //   | Intel Xeon E5-2696 v3                | KINGSTON SA400S37480G
        //   | 53 °C   Uso 1%  •  14,7 W            | 43 °C  Ocupado 53%
        //   |         Máx. da sessão: 56 °C às ... |        Máx. 44 °C
        // ------------------------------------------------------------------
        private sealed class Cartao
        {
            public readonly Control Painel;
            private readonly bool _compacto;
            private readonly Label _nome;
            private readonly Label _temp;
            private readonly Label _info;

            public Cartao(string titulo, Color cor, float fator, bool compacto)
            {
                _compacto = compacto;
                Func<int, int> px = v => (int)Math.Round(v * fator);

                var grade = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 3,
                    RowCount = 3,
                    BackColor = Cores.FundoCartao,
                    Margin = new Padding(px(4)),
                    Padding = new Padding(0, px(compacto ? 4 : 6), px(8), px(compacto ? 4 : 6))
                };
                grade.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, px(compacto ? 12 : 15)));  // faixa colorida + espaço
                grade.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));                           // temperatura
                grade.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));                       // informações
                for (int i = 0; i < 3; i++) grade.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                var celulaFaixa = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
                celulaFaixa.Controls.Add(new Panel { BackColor = cor, Width = px(compacto ? 4 : 5), Dock = DockStyle.Left });

                var lblTitulo = new Label
                {
                    Text = titulo,
                    Font = new Font("Segoe UI", compacto ? 8f : 9f, FontStyle.Bold),
                    ForeColor = cor,
                    AutoSize = true,
                    Margin = new Padding(0, 0, 0, px(2))
                };
                _nome = new Label
                {
                    Text = "Procurando...",
                    Font = new Font("Segoe UI", compacto ? 9f : 10.5f, FontStyle.Bold),
                    AutoSize = true,
                    Margin = new Padding(0)
                };
                _temp = new Label
                {
                    Text = "-- °C",
                    Font = new Font("Segoe UI", compacto ? 16f : 28f, FontStyle.Bold),
                    AutoSize = true,
                    ForeColor = Cores.SemDado,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, 0, px(compacto ? 8 : 14), 0)
                };
                _info = new Label
                {
                    AutoSize = true,
                    ForeColor = Color.DimGray,
                    Font = new Font("Segoe UI", compacto ? 8f : 9f),
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0)
                };

                grade.Controls.Add(celulaFaixa, 0, 0);
                grade.SetRowSpan(celulaFaixa, 3);
                grade.Controls.Add(lblTitulo, 1, 0);
                grade.SetColumnSpan(lblTitulo, 2);
                grade.Controls.Add(_nome, 1, 1);
                grade.SetColumnSpan(_nome, 2);
                grade.Controls.Add(_temp, 1, 2);
                grade.Controls.Add(_info, 2, 2);

                Painel = grade;
            }

            public void Atualizar(Dispositivo d, Configuracao cfg, KeyValuePair<double, DateTime>? maximo)
            {
                if (d == null || !d.Principal.HasValue)
                {
                    _nome.Text = d == null ? "Não detectado" : d.Nome;
                    _temp.Text = "-- °C";
                    _temp.ForeColor = Cores.SemDado;
                    _info.Text = "Sem sensor de temperatura";
                    return;
                }

                double t = d.Principal.Value;
                _nome.Text = d.Nome;
                _temp.Text = string.Format("{0:N0} °C", t);
                _temp.ForeColor = Cores.DoNivel(Cores.Nivel(t, cfg.Limite(d.Tipo)));

                var partes = new List<string>();
                if (d.Uso.HasValue)
                    partes.Add(string.Format(d.Tipo == TipoDispositivo.Disco ? "Ocupado {0:N0}%" : "Uso {0:N0}%", d.Uso.Value));
                if (d.Ventoinha.HasValue) partes.Add(string.Format("Ventoinha {0:N0} RPM", d.Ventoinha.Value));
                if (d.Energia.HasValue && !_compacto) partes.Add(string.Format("{0:N1} W", d.Energia.Value));

                string linhaMax = string.Empty;
                if (maximo.HasValue)
                {
                    linhaMax = _compacto
                        ? string.Format("Máx. {0:N0} °C", maximo.Value.Key)
                        : string.Format("Máx. da sessão: {0:N0} °C às {1:HH:mm:ss}", maximo.Value.Key, maximo.Value.Value);
                }
                _info.Text = (partes.Count > 0 ? string.Join("  •  ", partes) + Environment.NewLine : string.Empty) + linhaMax;
            }
        }
    }
}
