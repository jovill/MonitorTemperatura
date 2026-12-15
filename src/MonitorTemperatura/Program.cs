using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace MonitorTemperatura
{
    internal static class Program
    {
        private const string NomeMutex = @"Global\MonitorTemperaturaCpuGpu";

        /// <summary>
        /// Ponto de entrada.
        /// Argumentos:
        ///   --minimizado       abre só o ícone na bandeja (usado no login)
        ///   --instalar-tarefa  cria o início automático (usado pelo instalador)
        ///   --remover-tarefa   remove o início automático (usado pelo desinstalador)
        ///   --encerrar         fecha o monitor que estiver aberto (usado pelo instalador)
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            string comando = args.Length > 0 ? args[0].ToLowerInvariant() : string.Empty;
            switch (comando)
            {
                case "--instalar-tarefa":
                    return InicioAutomatico.Ativar(Application.ExecutablePath) ? 0 : 1;
                case "--remover-tarefa":
                    InicioAutomatico.Desativar();
                    return 0;
                case "--encerrar":
                    Instancia.EncerrarOutras();
                    return 0;
            }

            bool minimizado = args.Any(a => a.Equals("--minimizado", StringComparison.OrdinalIgnoreCase));

            bool primeiraInstancia;
            using (var mutex = new Mutex(true, NomeMutex, out primeiraInstancia))
            {
                if (!primeiraInstancia)
                {
                    if (!minimizado)
                    {
                        MessageBox.Show(
                            "O Monitor de Temperatura já está aberto. Procure o ícone ao lado do relógio do Windows.",
                            "Monitor de Temperatura", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => MostrarErro("Erro inesperado", e.Exception);

                MonitorContext contexto;
                try
                {
                    contexto = new MonitorContext(minimizado);
                }
                catch (Exception ex)
                {
                    MostrarErro("Não foi possível iniciar a leitura dos sensores", ex);
                    return 1;
                }

                using (contexto)
                {
                    Application.Run(contexto);
                }
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        internal static void MostrarErro(string titulo, Exception ex)
        {
            MessageBox.Show(titulo + ":\n\n" + ex.Message, "Monitor de Temperatura",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
