# Monitor de Temperatura (CPU e GPU)

Aplicativo para Windows que mostra a temperatura do processador e da placa de vídeo
em tempo real, com gráfico, alertas, histórico em CSV e ícone ao lado do relógio.

- **Linguagem:** C# 7.3
- **Plataforma:** .NET Framework 4.8 (já vem no Windows 10/11 e no Windows Server 2019+)
- **Interface:** Windows Forms + System.Windows.Forms.DataVisualization (gráfico)
- **Sensores:** LibreHardwareMonitorLib 0.9.6 (NuGet) + driver PawnIO
- **Instalador:** WiX Toolset 5.0.2 (gera um .msi)
- **Compilação:** .NET SDK (`dotnet build`), no VS Code ou no terminal

## Estrutura

```
MonitorTemperatura.sln
src/MonitorTemperatura/          aplicativo
  Program.cs                     ponto de entrada e comandos do instalador
  MonitorContext.cs              bandeja, leitura periódica, alertas, CSV
  MainForm.cs                    janela (cartões, gráfico, tabela, opções)
  Sensores.cs                    leitura dos sensores (LibreHardwareMonitor)
  Configuracao.cs                opções salvas em C:\ProgramData\MonitorTemperatura\config.ini
  HistoricoCsv.cs                histórico em C:\ProgramData\MonitorTemperatura\logs
  InicioAutomatico.cs            tarefa agendada de início com o Windows
  Instancia.cs                   fecha outras cópias (usado na atualização)
  Visual.cs                      cores, níveis e ícone dinâmico da bandeja
  app.manifest                   pede administrador e declara suporte a DPI
installer/                       instalador MSI (WiX)
  Package.wxs                    o que o MSI instala e executa
  Licenca.rtf                    texto da tela de licença
  redist/PawnIO_setup.exe        instalador do driver (vai dentro do MSI)
.vscode/                         tarefas de compilação e depuração
```

## Como usar no VS Code

1. Abra o VS Code **como administrador** (o app precisa de administrador para ler os sensores;
   sem isso a depuração com F5 não consegue iniciá-lo).
2. `Arquivo > Abrir Pasta...` e escolha esta pasta.
3. **Compilar:** `Ctrl+Shift+B` (tarefa "Compilar app (Debug)").
4. **Depurar:** `F5` (ponto de parada, variáveis, etc.).
5. **Executar sem depurar:** `Terminal > Executar Tarefa... > Executar app (Debug)`.
6. **Gerar o instalador:** `Terminal > Executar Tarefa... > Gerar instalador MSI (Release)`.
   O arquivo sai em `installer\bin\Release\MonitorTemperatura_Setup.msi`.

Pelo terminal:

```
dotnet build src\MonitorTemperatura\MonitorTemperatura.csproj
dotnet build installer\MonitorTemperatura.Instalador.wixproj -c Release
```

## Nova versão

1. Altere `<Version>` em `src/MonitorTemperatura/MonitorTemperatura.csproj` (ex.: 2.1.0).
2. Gere o MSI. O instalador pega a versão do .exe e substitui a anterior sozinho (MajorUpgrade).

## Instalação em outras máquinas

- Normal: dois cliques no `MonitorTemperatura_Setup.msi`.
- Silenciosa: `msiexec /i MonitorTemperatura_Setup.msi /qn`
- Sem início automático: `msiexec /i MonitorTemperatura_Setup.msi /qn INICIO_AUTOMATICO=0`
- Desinstalar: "Aplicativos instalados" ou `msiexec /x MonitorTemperatura_Setup.msi /qn`

O driver PawnIO é instalado só se ainda não existir e é mantido na desinstalação
(outros programas de hardware podem usá-lo).
