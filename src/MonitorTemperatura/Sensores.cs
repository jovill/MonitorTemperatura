using System;
using System.Collections.Generic;
using System.Linq;
using LibreHardwareMonitor.Hardware;

namespace MonitorTemperatura
{
    /// <summary>Tipos monitorados. A ordem define a ordem de exibição.</summary>
    public enum TipoDispositivo { CPU, GPU, PlacaMae, Disco }

    /// <summary>Um sensor de temperatura (ex.: "CPU Core #3").</summary>
    public sealed class SensorTemperatura
    {
        public string HwId;
        public string Dispositivo;
        public TipoDispositivo Tipo;
        public string Nome;
        public double Atual;
        public double Minima;
        public double Maxima;
    }

    /// <summary>Resumo de um processador, placa de vídeo, placa-mãe ou disco.</summary>
    public sealed class Dispositivo
    {
        public string HwId;
        public string Nome;
        public TipoDispositivo Tipo;
        public string Fabricante;   // Intel, AMD, NVIDIA (CPU/GPU)
        public int Ordem;           // 1, 2, 3... dentro do mesmo tipo
        public int TotalDoTipo;     // quantos dispositivos desse tipo existem
        public double? Principal;   // temperatura principal
        public double? Uso;         // % (CPU/GPU: carga; disco: espaço ocupado)
        public double? Ventoinha;   // RPM
        public double? Energia;     // W

        /// <summary>"CPU", "CPU 2", "GPU", "Disco 3", "Placa-mãe"...</summary>
        public string Rotulo
        {
            get { return TotalDoTipo > 1 ? Textos.Curto(Tipo) + " " + Ordem : Textos.Curto(Tipo); }
        }

        public bool EhCpuOuGpu
        {
            get { return Tipo == TipoDispositivo.CPU || Tipo == TipoDispositivo.GPU; }
        }
    }

    /// <summary>Nomes dos tipos para exibição.</summary>
    public static class Textos
    {
        public static string Curto(TipoDispositivo t)
        {
            switch (t)
            {
                case TipoDispositivo.GPU: return "GPU";
                case TipoDispositivo.PlacaMae: return "Placa-mãe";
                case TipoDispositivo.Disco: return "Disco";
                default: return "CPU";
            }
        }

        public static string Titulo(TipoDispositivo t)
        {
            switch (t)
            {
                case TipoDispositivo.GPU: return "PLACA DE VÍDEO";
                case TipoDispositivo.PlacaMae: return "PLACA-MÃE";
                case TipoDispositivo.Disco: return "DISCO";
                default: return "PROCESSADOR";
            }
        }

        public static string Extenso(TipoDispositivo t)
        {
            switch (t)
            {
                case TipoDispositivo.GPU: return "placa de vídeo";
                case TipoDispositivo.PlacaMae: return "placa-mãe";
                case TipoDispositivo.Disco: return "disco";
                default: return "processador";
            }
        }
    }

    /// <summary>Resultado de uma leitura completa.</summary>
    public sealed class Leitura
    {
        public DateTime Momento;
        public readonly List<SensorTemperatura> Temperaturas = new List<SensorTemperatura>();
        public readonly List<Dispositivo> Dispositivos = new List<Dispositivo>();
    }

    /// <summary>
    /// Lê os sensores usando a LibreHardwareMonitorLib.
    ///   Processadores Intel e AMD (um ou mais): registradores do processador, via driver PawnIO.
    ///   Placas de vídeo NVIDIA (NVAPI), AMD (ADL) e Intel: driver de vídeo instalado.
    ///   Placa-mãe: chip de monitoramento (Super I/O, ex.: Nuvoton, ITE), via driver PawnIO.
    ///   Discos SSD/HD/NVMe: S.M.A.R.T.
    /// </summary>
    public sealed class LeitorSensores : IDisposable
    {
        // Intel: "CPU Package". AMD Ryzen/EPYC/Threadripper: "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)".
        private static readonly string[] PreferenciaCpu = { "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "Core Max", "Package" };
        // NVIDIA, AMD e Intel usam "GPU Core"; algumas placas só informam outros nomes.
        private static readonly string[] PreferenciaGpu = { "GPU Core", "GPU Hot Spot", "GPU Package", "GPU Edge" };
        // Placa-mãe: nomes variam por fabricante do chip; sem eles, usa o maior valor válido.
        private static readonly string[] PreferenciaPlacaMae = { "System", "Motherboard", "Chipset", "PCH" };
        // NVMe: "Composite Temperature"; SATA: "Temperature".
        private static readonly string[] PreferenciaDisco = { "Composite Temperature", "Temperature", "Temperature #1" };

        private readonly Computer _computador;

        public LeitorSensores(bool discos, bool placaMae)
        {
            _computador = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsStorageEnabled = discos,
                IsMotherboardEnabled = placaMae
            };
            _computador.Open();
        }

        public Leitura Ler()
        {
            var leitura = new Leitura { Momento = DateTime.Now };

            foreach (IHardware hw in _computador.Hardware)
            {
                TipoDispositivo tipo;
                if (!TentarObterTipo(hw.HardwareType, out tipo)) continue;

                hw.Update();
                var sensores = new List<ISensor>(hw.Sensors);
                foreach (IHardware sub in hw.SubHardware)
                {
                    sub.Update();
                    sensores.AddRange(sub.Sensors);
                }

                var disp = new Dispositivo
                {
                    HwId = hw.Identifier.ToString(),
                    Nome = hw.Name.Trim(),
                    Tipo = tipo,
                    Fabricante = Fabricante(hw)
                };
                double? usoAlternativo = null;
                var temps = new List<SensorTemperatura>();

                foreach (ISensor s in sensores)
                {
                    if (!s.Value.HasValue) continue;
                    double valor = s.Value.Value;

                    switch (s.SensorType)
                    {
                        case SensorType.Temperature:
                            if (!TemperaturaValida(tipo, s.Name, valor)) break;
                            temps.Add(new SensorTemperatura
                            {
                                HwId = disp.HwId,
                                Dispositivo = disp.Nome,
                                Tipo = tipo,
                                Nome = s.Name,
                                Atual = valor,
                                Minima = s.Min.HasValue ? s.Min.Value : valor,
                                Maxima = s.Max.HasValue ? s.Max.Value : valor
                            });
                            break;

                        case SensorType.Load:
                            if ((tipo == TipoDispositivo.CPU && s.Name == "CPU Total") ||
                                (tipo == TipoDispositivo.GPU && s.Name == "GPU Core") ||
                                (tipo == TipoDispositivo.Disco && s.Name == "Used Space"))
                                disp.Uso = valor;
                            else if (tipo == TipoDispositivo.GPU && s.Name == "D3D 3D" && !usoAlternativo.HasValue)
                                usoAlternativo = valor;   // placas Intel informam o uso só por aqui
                            break;

                        case SensorType.Fan:
                            // 0 RPM = conector sem ventoinha
                            if (!disp.Ventoinha.HasValue && valor > 0) disp.Ventoinha = valor;
                            break;

                        case SensorType.Power:
                            if (s.Name == "CPU Package" || s.Name == "GPU Package" || s.Name == "Package") disp.Energia = valor;
                            else if (!disp.Energia.HasValue) disp.Energia = valor;
                            break;
                    }
                }

                if (!disp.Uso.HasValue) disp.Uso = usoAlternativo;
                disp.Principal = EscolherPrincipal(temps, tipo);
                leitura.Temperaturas.AddRange(temps);
                leitura.Dispositivos.Add(disp);
            }

            // Ordem estável: CPU, GPU (dedicadas antes das integradas Intel), placa-mãe, discos
            List<Dispositivo> ordenados = leitura.Dispositivos
                .OrderBy(d => d.Tipo)
                .ThenBy(d => d.Tipo == TipoDispositivo.GPU && d.Fabricante == "Intel" ? 1 : 0)
                .ThenBy(d => d.HwId, StringComparer.Ordinal)
                .ToList();
            foreach (TipoDispositivo t in Enum.GetValues(typeof(TipoDispositivo)))
            {
                List<Dispositivo> doTipo = ordenados.Where(d => d.Tipo == t).ToList();
                for (int i = 0; i < doTipo.Count; i++)
                {
                    doTipo[i].Ordem = i + 1;
                    doTipo[i].TotalDoTipo = doTipo.Count;
                }
            }
            leitura.Dispositivos.Clear();
            leitura.Dispositivos.AddRange(ordenados);

            var ordemHw = ordenados.Select((d, i) => new { d.HwId, i }).ToDictionary(x => x.HwId, x => x.i);
            List<SensorTemperatura> tempsOrdenadas = leitura.Temperaturas.OrderBy(t => ordemHw[t.HwId]).ToList(); // OrderBy é estável
            leitura.Temperaturas.Clear();
            leitura.Temperaturas.AddRange(tempsOrdenadas);

            return leitura;
        }

        /// <summary>
        /// Descarta leituras que não são temperaturas reais:
        ///   - "Distance to TjMax" (CPU Intel) e limites do fabricante ("Warning"/"Critical" em discos NVMe);
        ///   - entradas da placa-mãe sem sensor conectado, que costumam mostrar valores como 0, 101,5 ou 127 °C;
        ///   - valores fora de qualquer faixa física possível.
        /// </summary>
        private static bool TemperaturaValida(TipoDispositivo tipo, string nome, double valor)
        {
            if (nome.IndexOf("Distance", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (nome.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (nome.IndexOf("Critical", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (nome.IndexOf("Limit", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (valor <= 0 || valor >= 150) return false;
            if (tipo == TipoDispositivo.PlacaMae && valor >= 100) return false;
            return true;
        }

        private static double? EscolherPrincipal(List<SensorTemperatura> temps, TipoDispositivo tipo)
        {
            string[] preferencia;
            switch (tipo)
            {
                case TipoDispositivo.GPU: preferencia = PreferenciaGpu; break;
                case TipoDispositivo.PlacaMae: preferencia = PreferenciaPlacaMae; break;
                case TipoDispositivo.Disco: preferencia = PreferenciaDisco; break;
                default: preferencia = PreferenciaCpu; break;
            }
            foreach (string nome in preferencia)
            {
                SensorTemperatura achado = temps.FirstOrDefault(t => t.Nome == nome);
                if (achado != null) return achado.Atual;
            }

            // Na placa-mãe, o sensor "CPU" repete (com menos precisão) a temperatura do processador: fica de fora
            IEnumerable<SensorTemperatura> candidatos = tipo == TipoDispositivo.PlacaMae
                ? temps.Where(t => t.Nome.IndexOf("CPU", StringComparison.OrdinalIgnoreCase) < 0)
                : temps;
            if (!candidatos.Any()) candidatos = temps;
            if (!candidatos.Any()) return null;
            return candidatos.Max(t => t.Atual);
        }

        private static string Fabricante(IHardware hw)
        {
            switch (hw.HardwareType)
            {
                case HardwareType.GpuNvidia: return "NVIDIA";
                case HardwareType.GpuAmd: return "AMD";
                case HardwareType.GpuIntel: return "Intel";
                case HardwareType.Cpu:
                    string id = hw.Identifier.ToString().ToLowerInvariant();
                    if (id.Contains("amd")) return "AMD";
                    if (id.Contains("intel")) return "Intel";
                    break;
            }
            return string.Empty;
        }

        private static bool TentarObterTipo(HardwareType tipoHw, out TipoDispositivo tipo)
        {
            switch (tipoHw)
            {
                case HardwareType.Cpu:
                    tipo = TipoDispositivo.CPU;
                    return true;
                case HardwareType.GpuNvidia:
                case HardwareType.GpuAmd:
                case HardwareType.GpuIntel:
                    tipo = TipoDispositivo.GPU;
                    return true;
                case HardwareType.Motherboard:
                    tipo = TipoDispositivo.PlacaMae;
                    return true;
                case HardwareType.Storage:
                    tipo = TipoDispositivo.Disco;
                    return true;
                default:
                    tipo = TipoDispositivo.CPU;
                    return false;
            }
        }

        public void Dispose()
        {
            try { _computador.Close(); } catch { }
        }
    }
}
