using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace MonitorTemperatura
{
    /// <summary>
    /// Controla o aplicativo: leitura periódica, ícone da bandeja, alertas e histórico.
    /// A janela é criada sempre (para o gráfico acumular histórico), mas só aparece
    /// quando o usuário pede. Assim o modo --minimizado não mostra nada além do ícone.
    /// </summary>
    public sealed class MonitorContext : ApplicationContext
    {
        private readonly Configuracao _cfg;
        private readonly LeitorSensores _leitor;
        private readonly MainForm _janela;
        private readonly NotifyIcon _bandeja;
        private readonly GeradorIcone _icones = new GeradorIcone();
        private readonly Timer _timer;
        private readonly Dictionary<string, DateTime> _ultimoAlerta = new Dictionary<string, DateTime>(); // por dispositivo
        private bool _avisouBandeja;
        private bool _encerrando;

        public MonitorContext(bool minimizado)
        {
            _cfg = Configuracao.Carregar();
            _leitor = new LeitorSensores(_cfg.MonitorarDiscos, _cfg.MonitorarPlacaMae);

            _janela = new MainForm(_cfg);
            _janela.FormClosed += (s, e) => ExitThread();
            _janela.IntervaloAlterado += (s, e) => _timer.Interval = Math.Max(1, _cfg.IntervaloSeg) * 1000;
            _janela.Minimizou += (s, e) =>
            {
                if (_avisouBandeja) return;
                _avisouBandeja = true;
                _bandeja.ShowBalloonTip(3000, "Monitor de Temperatura",
                    "Continuo monitorando aqui ao lado do relógio. Clique duas vezes para abrir.", ToolTipIcon.Info);
            };

            var menu = new ContextMenuStrip();
            menu.Items.Add("Abrir", null, (s, e) => MostrarJanela());
            menu.Items.Add("Pasta de históricos (CSV)", null, (s, e) => AbrirPastaHistorico());
            menu.Items.Add("Sobre...", null, (s, e) => _janela.MostrarSobre());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Sair", null, (s, e) => ExitThread());

            _bandeja = new NotifyIcon
            {
                Text = "Monitor de Temperatura",
                Icon = _janela.Icon,
                ContextMenuStrip = menu,
                Visible = true
            };
            _bandeja.DoubleClick += (s, e) => MostrarJanela();

            _avisouBandeja = minimizado;
            _timer = new Timer { Interval = Math.Max(1, _cfg.IntervaloSeg) * 1000 };
            _timer.Tick += (s, e) => Atualizar();

            Atualizar();
            _timer.Start();

            if (!minimizado) MostrarJanela();
        }

        private void MostrarJanela()
        {
            _janela.ShowInTaskbar = true;
            _janela.Show();
            if (_janela.WindowState == FormWindowState.Minimized) _janela.WindowState = FormWindowState.Normal;
            _janela.Activate();
        }

        private static void AbrirPastaHistorico()
        {
            Directory.CreateDirectory(HistoricoCsv.Pasta);
            Process.Start("explorer.exe", "\"" + HistoricoCsv.Pasta + "\"");
        }

        private void Atualizar()
        {
            try
            {
                Leitura leitura = _leitor.Ler();
                _janela.Exibir(leitura);
                AtualizarBandeja(leitura);
                VerificarAlertas(leitura);
                if (_cfg.GravarCsv) HistoricoCsv.Registrar(leitura);
            }
            catch (Exception ex)
            {
                _janela.MostrarStatus("Erro na leitura: " + ex.Message);
            }
        }

        /// <summary>
        /// O número do ícone é o processador mais quente (ou a placa de vídeo mais quente, se não houver leitura de CPU);
        /// a cor é a pior situação entre todos os dispositivos (inclusive placa-mãe e discos).
        /// A dica lista CPU e GPU e resume placa-mãe e discos (o Windows limita a dica a 63 caracteres).
        /// </summary>
        private void AtualizarBandeja(Leitura leitura)
        {
            int pior = 0;
            var partes = new List<string>();
            double? maiorCpu = null, maiorGpu = null, maiorDisco = null, placaMae = null;

            foreach (Dispositivo d in leitura.Dispositivos)
            {
                if (!d.Principal.HasValue) continue;
                double t = d.Principal.Value;
                pior = Math.Max(pior, Cores.Nivel(t, _cfg.Limite(d.Tipo)));
                switch (d.Tipo)
                {
                    case TipoDispositivo.CPU:
                        maiorCpu = Math.Max(maiorCpu ?? t, t);
                        partes.Add(string.Format("{0} {1:N0}°", d.Rotulo, t));
                        break;
                    case TipoDispositivo.GPU:
                        maiorGpu = Math.Max(maiorGpu ?? t, t);
                        partes.Add(string.Format("{0} {1:N0}°", d.Rotulo, t));
                        break;
                    case TipoDispositivo.PlacaMae:
                        placaMae = Math.Max(placaMae ?? t, t);
                        break;
                    case TipoDispositivo.Disco:
                        maiorDisco = Math.Max(maiorDisco ?? t, t);
                        break;
                }
            }
            if (placaMae.HasValue) partes.Add(string.Format("Placa {0:N0}°", placaMae.Value));
            if (maiorDisco.HasValue) partes.Add(string.Format("Disco {0:N0}°", maiorDisco.Value));
            double? numero = maiorCpu ?? maiorGpu;

            if (numero.HasValue) _bandeja.Icon = _icones.Gerar(numero.Value, Cores.DoNivel(pior));

            string texto = partes.Count > 0 ? string.Join(" | ", partes) : "Monitor de Temperatura";
            _bandeja.Text = texto.Length > 63 ? texto.Substring(0, 63) : texto; // limite do Windows
        }

        /// <summary>No máximo um alerta por minuto para cada dispositivo.</summary>
        private void VerificarAlertas(Leitura leitura)
        {
            foreach (Dispositivo d in leitura.Dispositivos)
            {
                if (!d.Principal.HasValue) continue;
                double t = d.Principal.Value;
                int limite = _cfg.Limite(d.Tipo);
                DateTime ultimo;
                if (!_ultimoAlerta.TryGetValue(d.HwId, out ultimo)) ultimo = DateTime.MinValue;
                if (t < limite || (leitura.Momento - ultimo).TotalSeconds < 60) continue;

                _ultimoAlerta[d.HwId] = leitura.Momento;
                string titulo = "Temperatura alta: " + Textos.Extenso(d.Tipo)
                                + (d.TotalDoTipo > 1 ? " " + d.Ordem : string.Empty);
                _bandeja.ShowBalloonTip(5000, titulo,
                    string.Format("{0} a {1:N0} °C (limite: {2} °C)", d.Nome, t, limite), ToolTipIcon.Warning);
                SystemSounds.Exclamation.Play();
            }
        }

        protected override void ExitThreadCore()
        {
            if (_encerrando) return;
            _encerrando = true;
            _timer.Stop();
            _bandeja.Visible = false;
            if (_janela.Visible) _janela.Hide();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _bandeja.Dispose();
                _janela.Dispose();
                _icones.Dispose();
                _leitor.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
