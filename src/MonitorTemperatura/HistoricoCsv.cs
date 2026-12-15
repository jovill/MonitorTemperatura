using System;
using System.IO;
using System.Linq;
using System.Text;

namespace MonitorTemperatura
{
    /// <summary>
    /// Grava o histórico em C:\ProgramData\MonitorTemperatura\logs\temperatura_AAAA-MM-DD.csv
    /// (separador ";" e vírgula decimal, para abrir direto no Excel em português).
    /// </summary>
    public static class HistoricoCsv
    {
        public static string Pasta { get { return Path.Combine(Configuracao.PastaDados, "logs"); } }

        private static string _arquivoAtual;
        private static string _cabecalhoAtual;

        public static void Registrar(Leitura leitura)
        {
            if (leitura.Temperaturas.Count == 0) return;

            Directory.CreateDirectory(Pasta);
            string cabecalho = "DataHora;" + string.Join(";", leitura.Temperaturas.Select(t => t.Dispositivo + " - " + t.Nome));
            string arquivo = EscolherArquivo(leitura.Momento, cabecalho);

            var sb = new StringBuilder();
            if (!File.Exists(arquivo)) sb.AppendLine(cabecalho);
            sb.Append(leitura.Momento.ToString("yyyy-MM-dd HH:mm:ss")).Append(';');
            sb.AppendLine(string.Join(";", leitura.Temperaturas.Select(t => t.Atual.ToString("0.0"))));

            File.AppendAllText(arquivo, sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>
        /// Um arquivo por dia. Se os sensores mudarem (ex.: discos ligados/desligados), as colunas
        /// deixariam de bater; nesse caso grava em temperatura_AAAA-MM-DD_2.csv, _3, ...
        /// </summary>
        private static string EscolherArquivo(DateTime momento, string cabecalho)
        {
            string baseNome = Path.Combine(Pasta, "temperatura_" + momento.ToString("yyyy-MM-dd"));
            if (_arquivoAtual != null && _cabecalhoAtual == cabecalho && _arquivoAtual.StartsWith(baseNome, StringComparison.Ordinal))
                return _arquivoAtual;

            for (int n = 1; ; n++)
            {
                string candidato = baseNome + (n == 1 ? "" : "_" + n) + ".csv";
                if (!File.Exists(candidato) || PrimeiraLinha(candidato) == cabecalho)
                {
                    _arquivoAtual = candidato;
                    _cabecalhoAtual = cabecalho;
                    return candidato;
                }
            }
        }

        private static string PrimeiraLinha(string arquivo)
        {
            using (var leitor = new StreamReader(arquivo, Encoding.UTF8, true))
                return leitor.ReadLine();
        }
    }
}
