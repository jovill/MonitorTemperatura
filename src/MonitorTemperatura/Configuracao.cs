using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace MonitorTemperatura
{
    /// <summary>
    /// Opções do usuário, salvas em C:\ProgramData\MonitorTemperatura\config.ini
    /// e mantidas entre uma abertura e outra.
    /// </summary>
    public sealed class Configuracao
    {
        public int LimiteCpu = 80;
        public int LimiteGpu = 83;
        public int LimitePlacaMae = 75;
        public int LimiteDisco = 60;
        public int IntervaloSeg = 2;
        public int PeriodoGraficoMin = 10;      // 10, 30 ou 60
        public bool GravarCsv;
        public bool SempreVisivel;
        public bool MonitorarDiscos = true;
        public bool MonitorarPlacaMae = true;
        public bool SecundariosNoGrafico;       // linhas de placa-mãe e discos no gráfico

        public static readonly int[] IntervalosPermitidos = { 1, 2, 5, 10, 30 };
        public static readonly int[] PeriodosPermitidos = { 10, 30, 60 };
        public const int PeriodoMaximoMin = 60;

        public static string PastaDados
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "MonitorTemperatura");
            }
        }

        private static string Arquivo { get { return Path.Combine(PastaDados, "config.ini"); } }

        public int Limite(TipoDispositivo tipo)
        {
            switch (tipo)
            {
                case TipoDispositivo.GPU: return LimiteGpu;
                case TipoDispositivo.PlacaMae: return LimitePlacaMae;
                case TipoDispositivo.Disco: return LimiteDisco;
                default: return LimiteCpu;
            }
        }

        public static Configuracao Carregar()
        {
            var cfg = new Configuracao();
            try
            {
                if (!File.Exists(Arquivo)) return cfg;
                foreach (string linha in File.ReadAllLines(Arquivo, Encoding.UTF8))
                {
                    int i = linha.IndexOf('=');
                    if (i <= 0) continue;
                    string chave = linha.Substring(0, i).Trim();
                    string valor = linha.Substring(i + 1).Trim();
                    int n;
                    switch (chave)
                    {
                        case "LimiteCpu": if (int.TryParse(valor, out n)) cfg.LimiteCpu = Limitar(n, 40, 110); break;
                        case "LimiteGpu": if (int.TryParse(valor, out n)) cfg.LimiteGpu = Limitar(n, 40, 110); break;
                        case "LimitePlacaMae": if (int.TryParse(valor, out n)) cfg.LimitePlacaMae = Limitar(n, 30, 110); break;
                        case "LimiteDisco": if (int.TryParse(valor, out n)) cfg.LimiteDisco = Limitar(n, 30, 110); break;
                        case "IntervaloSeg": if (int.TryParse(valor, out n)) cfg.IntervaloSeg = Limitar(n, 1, 60); break;
                        case "PeriodoGraficoMin": if (int.TryParse(valor, out n)) cfg.PeriodoGraficoMin = Limitar(n, 1, PeriodoMaximoMin); break;
                        case "GravarCsv": cfg.GravarCsv = valor == "1"; break;
                        case "SempreVisivel": cfg.SempreVisivel = valor == "1"; break;
                        case "MonitorarDiscos": cfg.MonitorarDiscos = valor != "0"; break;
                        case "MonitorarPlacaMae": cfg.MonitorarPlacaMae = valor != "0"; break;
                        case "SecundariosNoGrafico": cfg.SecundariosNoGrafico = valor == "1"; break;
                    }
                }
            }
            catch
            {
                // arquivo corrompido: usa os padrões
            }
            return cfg;
        }

        public void Salvar()
        {
            try
            {
                Directory.CreateDirectory(PastaDados);
                var sb = new StringBuilder();
                sb.AppendLine("# Monitor de Temperatura - configurações");
                sb.AppendLine("LimiteCpu=" + LimiteCpu.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("LimiteGpu=" + LimiteGpu.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("LimitePlacaMae=" + LimitePlacaMae.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("LimiteDisco=" + LimiteDisco.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("IntervaloSeg=" + IntervaloSeg.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("PeriodoGraficoMin=" + PeriodoGraficoMin.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("GravarCsv=" + (GravarCsv ? "1" : "0"));
                sb.AppendLine("SempreVisivel=" + (SempreVisivel ? "1" : "0"));
                sb.AppendLine("SecundariosNoGrafico=" + (SecundariosNoGrafico ? "1" : "0"));
                sb.AppendLine("# 0 = não ler (exige reabrir o monitor)");
                sb.AppendLine("MonitorarDiscos=" + (MonitorarDiscos ? "1" : "0"));
                sb.AppendLine("MonitorarPlacaMae=" + (MonitorarPlacaMae ? "1" : "0"));
                File.WriteAllText(Arquivo, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
                // sem permissão de escrita: segue com os valores em memória
            }
        }

        private static int Limitar(int v, int min, int max)
        {
            return Math.Min(Math.Max(v, min), max);
        }
    }
}
