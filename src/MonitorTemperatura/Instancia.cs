using System.Diagnostics;

namespace MonitorTemperatura
{
    public static class Instancia
    {
        /// <summary>Fecha outras cópias do monitor (usado antes de atualizar ou desinstalar).</summary>
        public static void EncerrarOutras()
        {
            int atual = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("MonitorTemperatura"))
            {
                try
                {
                    if (p.Id == atual) continue;
                    p.Kill();
                    p.WaitForExit(5000);
                }
                catch
                {
                    // processo já terminou ou sem acesso
                }
                finally
                {
                    p.Dispose();
                }
            }
        }
    }
}
