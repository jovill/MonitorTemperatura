using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;

namespace MonitorTemperatura
{
    /// <summary>
    /// Início automático com o Windows por meio de uma tarefa agendada com privilégio
    /// mais alto. Assim o monitor abre no login já como administrador, sem o aviso do UAC.
    /// </summary>
    public static class InicioAutomatico
    {
        public const string NomeTarefa = "MonitorTemperatura";

        public static bool Existe()
        {
            return Schtasks("/Query /TN \"" + NomeTarefa + "\"") == 0;
        }

        public static bool Ativar(string caminhoExe)
        {
            // SID S-1-5-32-544 = grupo Administradores (igual em qualquer idioma do Windows)
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>Abre o Monitor de Temperatura (CPU e GPU) minimizado na bandeja ao entrar no Windows.</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><Delay>PT15S</Delay></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><GroupId>S-1-5-32-544</GroupId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec>\r\n" +
                "    <Command>\"" + SecurityElement.Escape(caminhoExe) + "\"</Command>\r\n" +
                "    <Arguments>--minimizado</Arguments>\r\n" +
                "  </Exec></Actions>\r\n" +
                "</Task>\r\n";

            string arquivoXml = Path.Combine(Path.GetTempPath(), "MonitorTemperatura_tarefa.xml");
            try
            {
                File.WriteAllText(arquivoXml, xml, Encoding.Unicode);
                return Schtasks("/Create /TN \"" + NomeTarefa + "\" /XML \"" + arquivoXml + "\" /F") == 0;
            }
            finally
            {
                try { File.Delete(arquivoXml); } catch { }
            }
        }

        public static void Desativar()
        {
            Schtasks("/Delete /TN \"" + NomeTarefa + "\" /F");
        }

        private static int Schtasks(string argumentos)
        {
            var psi = new ProcessStartInfo("schtasks.exe", argumentos)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (Process p = Process.Start(psi))
            {
                p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit(15000);
                return p.HasExited ? p.ExitCode : -1;
            }
        }
    }
}
