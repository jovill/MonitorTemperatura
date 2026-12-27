# Monitor de Temperatura

[![Última versão](https://img.shields.io/github/v/release/jovill/MonitorTemperatura?label=vers%C3%A3o)](https://github.com/jovill/MonitorTemperatura/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/jovill/MonitorTemperatura/total?label=downloads)](https://github.com/jovill/MonitorTemperatura/releases)

Aplicativo para Windows que mostra em tempo real a temperatura do **processador**, da
**placa de vídeo**, da **placa-mãe** e dos **discos**, com gráfico, alertas, histórico em CSV
e ícone dinâmico ao lado do relógio.

Versão atual: **2.2.0**

## ⬇️ Download

**[Baixar o instalador mais recente (MonitorTemperatura_Setup.msi)](https://github.com/jovill/MonitorTemperatura/releases/latest/download/MonitorTemperatura_Setup.msi)**

O link acima sempre baixa a última versão publicada. As versões anteriores e as notas de cada
uma estão na página de [Releases](https://github.com/jovill/MonitorTemperatura/releases).

1. Baixe o .msi e dê dois cliques. Ele já inclui a biblioteca de sensores e o driver PawnIO.
2. Se o Windows mostrar o aviso do SmartScreen, clique em **Mais informações** e depois em
   **Executar assim mesmo** (o instalador ainda não tem assinatura digital).
3. Instalação silenciosa: `msiexec /i MonitorTemperatura_Setup.msi /qn`

Requisitos: Windows 10/11 ou Windows Server 2019+, x64, com .NET Framework 4.8 (já vem no Windows).

## Funcionalidades

- Cartões com a temperatura atual de cada dispositivo, coloridos pelo nível (normal, atenção, crítico)
- Gráfico dos últimos 10, 30 ou 60 minutos
- Alertas quando um limite configurado é ultrapassado
- Ícone na bandeja que mostra a temperatura e muda de cor
- Histórico diário em CSV (opcional)
- Início automático com o Windows, já minimizado na bandeja
- Menu **Ajuda > Sobre** com versão, data, desenvolvedor, links do GitHub e bibliotecas utilizadas
- Instalador MSI em português, com instalação silenciosa e assinatura digital opcional

## Tecnologias

| Item         | Versão / detalhe                                                    |
|--------------|---------------------------------------------------------------------|
| Linguagem    | C# 7.3                                                              |
| Plataforma   | .NET Framework 4.8, x64 (já vem no Windows 10/11 e no Server 2019+) |
| Interface    | Windows Forms + System.Windows.Forms.DataVisualization (gráfico)     |
| Sensores     | LibreHardwareMonitorLib 0.9.6 (NuGet, MPL 2.0) + driver PawnIO      |
| Instalador   | WiX Toolset 5.0.2 (gera um .msi)                                    |
| Compilação   | .NET SDK (`dotnet build`), no VS Code ou no terminal                |

## Requisitos para compilar

- Windows 10/11 ou Windows Server, x64
- [.NET SDK](https://dotnet.microsoft.com/download) (6 ou mais recente). O WiX é baixado
  automaticamente pelo NuGet, não precisa instalar.
- Developer Pack do .NET Framework 4.8 (normalmente já presente; o SDK avisa se faltar)
- **Privilégios de administrador** para executar o app (necessários para ler os sensores)

## Compilar e executar

### No VS Code

1. Abra o VS Code **como administrador** (sem isso a depuração com F5 não consegue iniciar o app).
2. `Arquivo > Abrir Pasta...` e escolha esta pasta. Aceite instalar as extensões recomendadas.
3. **Compilar:** `Ctrl+Shift+B` (tarefa "Compilar app (Debug)").
4. **Depurar:** `F5`.
5. **Executar sem depurar:** `Terminal > Executar Tarefa... > Executar app (Debug)`.
6. **Gerar o instalador:** `Terminal > Executar Tarefa... > Gerar instalador MSI (Release)`.
   Depois, "Abrir pasta do instalador" abre `installer\bin\Release`.

### No terminal

```powershell
# App (sai em src\MonitorTemperatura\bin\Debug\net48\MonitorTemperatura.exe)
dotnet build src\MonitorTemperatura\MonitorTemperatura.csproj

# Instalador (compila o app em Release e gera installer\bin\Release\MonitorTemperatura_Setup.msi)
dotnet build installer\MonitorTemperatura.Instalador.wixproj -c Release
```

### Argumentos de linha de comando

| Argumento           | Uso                                                       |
|---------------------|-----------------------------------------------------------|
| *(nenhum)*          | abre a janela principal                                   |
| `--minimizado`      | abre só o ícone na bandeja (usado no login)               |
| `--instalar-tarefa` | cria a tarefa agendada de início automático (instalador)  |
| `--remover-tarefa`  | remove a tarefa agendada (desinstalador)                  |
| `--encerrar`        | fecha o monitor que estiver aberto (instalador)           |

Só uma cópia do app roda por vez; abrir de novo mostra um aviso apontando para a bandeja.

## Configuração e arquivos gerados

| O quê        | Onde                                                          |
|--------------|---------------------------------------------------------------|
| Opções       | `C:\ProgramData\MonitorTemperatura\config.ini`                |
| Histórico    | `C:\ProgramData\MonitorTemperatura\logs\temperatura_AAAA-MM-DD.csv` |
| Início automático | tarefa agendada `MonitorTemperatura`                     |

As opções podem ser alteradas na própria janela. Valores padrão do `config.ini`:

```ini
LimiteCpu=80           ; °C (40–110)
LimiteGpu=83           ; °C (40–110)
LimitePlacaMae=75      ; °C (30–110)
LimiteDisco=60         ; °C (30–110)
IntervaloSeg=2         ; leitura a cada 1, 2, 5, 10 ou 30 s
PeriodoGraficoMin=10   ; 10, 30 ou 60 min
MonitorarDiscos=1      ; 0 = não ler (exige reabrir o monitor)
MonitorarPlacaMae=1    ; 0 = não ler (exige reabrir o monitor)
```

## Estrutura

```
MonitorTemperatura.sln
src/MonitorTemperatura/          aplicativo
  Program.cs                     ponto de entrada e comandos do instalador
  MonitorContext.cs              bandeja, leitura periódica, alertas, CSV
  MainForm.cs                    janela (cartões, gráfico, tabela, opções)
  Sensores.cs                    leitura dos sensores (LibreHardwareMonitor)
  Configuracao.cs                leitura e gravação do config.ini
  HistoricoCsv.cs                histórico diário em CSV
  InicioAutomatico.cs            tarefa agendada de início com o Windows
  Instancia.cs                   fecha outras cópias (usado na atualização)
  Visual.cs                      cores, níveis e ícone dinâmico da bandeja
  app.manifest                   pede administrador e declara suporte a DPI
installer/                       instalador MSI (WiX)
  Package.wxs                    o que o MSI instala e executa
  Licenca.rtf                    texto da tela de licença
  redist/PawnIO_setup.exe        instalador do driver (vai dentro do MSI)
tools/
  assinar.ps1                    assina .exe/.msi (chamado pela compilação)
  criar-certificado-interno.ps1  cria um certificado de assinatura autoassinado
docs/                            documentação técnica, manual e guia do desenvolvedor (PDF e DOCX)
.vscode/                         tarefas de compilação e depuração
configuracao-vscode/             cópia de .vscode/ para restaurar a configuração
```

## Nova versão

1. Altere `<Version>` em [MonitorTemperatura.csproj](src/MonitorTemperatura/MonitorTemperatura.csproj).
2. Gere o MSI. O instalador pega a versão do .exe e substitui a anterior sozinho (MajorUpgrade).

## Assinatura digital (opcional)

A compilação assina o `.exe` e o `.msi` automaticamente **somente** se a variável de ambiente
`MONITOR_CERT_THUMBPRINT` tiver a impressão digital de um certificado de assinatura de código
instalado em "Pessoal" (com chave privada). Sem ela, a compilação gera arquivos sem assinatura.

- **Certificado comprado (OV/EV):** instale-o e rode `setx MONITOR_CERT_THUMBPRINT <thumbprint>`.
- **Certificado interno:** em um PowerShell como administrador:

  ```powershell
  .\tools\criar-certificado-interno.ps1 -Nome "Minha Empresa" -ConfiarNesteComputador
  ```

  O script cria o certificado, exporta o `.cer` (para distribuir por GPO) e define a variável.
  Ele **não** remove o aviso do SmartScreen em máquinas que não confiam no certificado.

Reabra o VS Code/terminal após definir a variável. Arquivos `.pfx`/`.p12` são ignorados pelo git
e nunca devem ser versionados.

## Instalação em outras máquinas

- Normal: dois cliques no `MonitorTemperatura_Setup.msi`.
- Silenciosa: `msiexec /i MonitorTemperatura_Setup.msi /qn`
- Sem início automático: `msiexec /i MonitorTemperatura_Setup.msi /qn INICIO_AUTOMATICO=0`
- Desinstalar: "Aplicativos instalados" ou `msiexec /x MonitorTemperatura_Setup.msi /qn`

O driver PawnIO é instalado só se ainda não existir (inclusive se tiver sido removido antes) e é mantido na desinstalação
(outros programas de hardware podem usá-lo).

## Documentação

Em [docs/](docs/), em PDF e DOCX:

- **Manual** — uso do aplicativo pelo usuário final
- **Documentação técnica** — arquitetura, instalador e assinatura digital
- **Guia do desenvolvedor** — ambiente, compilação e manutenção

## Licenças de terceiros

- [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) — MPL 2.0
- [PawnIO](https://pawnio.eu/) — driver distribuído com o instalador
- [WiX Toolset](https://wixtoolset.org/) — usado só na compilação
