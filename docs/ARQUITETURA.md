# Arquitetura — Tekla

Documento técnico vivo descrevendo como o **Tekla** é estruturado, compilado e atualizado.

---

## 1. Visão Geral e Princípios

- **Zero dependências externas:** escrito em C# (.NET Framework 4.x + WPF + WinForms `NotifyIcon`), compilado diretamente com o `csc.exe` nativo do Windows 10/11.
- **Binário único e portátil:** todo o aplicativo vive em um único `Tekla.exe` (~130 KB), sem instalador, sem Runtime extra e sem pastas espalhadas no sistema.
- **Privacidade local:** configurações e chave da API ficam exclusivamente em `%AppData%\Tekla\config.json`. O repositório contém apenas código-fonte, assets visuais e documentação.

---

## 2. Estrutura de Módulos (`src/`)

| Arquivo | Responsabilidade |
| :--- | :--- |
| `AppInfo.cs` | Metadados do assembly, versão semântica, repositório GitHub padrão e prompt-base de estilo |
| `Program.cs` | Controle de instância única (`Mutex` + `EventWaitHandle`), `NotifyIcon` na bandeja do Windows, agendamento de verificação de updates e ciclo de vida |
| `MainWindow.cs` | Interface WPF flutuante sem bordas: Onboarding, Workspace (Reescrever + Traduzir + Histórico + Refinamento) e Configurações inline |
| `ThemePalette.cs` | Tokens de cor congelados (`Freezable`) para os temas **Papel (Claro)** e **Grafite (Escuro)** |
| `GlobalHotkey.cs` | Interop Win32 (`RegisterHotKey` / `UnregisterHotKey`) via `HwndSource` e formatação amigável de teclas |
| `GeminiClient.cs` | Cliente REST (`HttpClient` com TLS 1.2, `Expect100Continue=false`, sem Nagle) com **streaming SSE em tempo real** (`:streamGenerateContent?alt=sse`), redução automática do modo de pensamento (`thinkingConfig`), **autodescoberta priorizando modelos rápidos** (`/v1beta/models`) e fallback automático |
| `ConfigManager.cs` | Leitura/gravação segura de `%AppData%\Tekla\config.json` e registro opcional em `HKCU\...\Run` somente sob ação explícita do usuário |
| `UpdateService.cs` | Consulta à API de GitHub Releases, comparação SemVer, validação de cabeçalho PE (`MZ`) e substituição atômica via script PowerShell temporário |
| `IconFactory.cs` | Renderização vetorial GDI+ em tempo de execução para o ícone da bandeja (estado normal e estado com indicador terracota de atualização) |

---

## 3. Pipeline de Build e Release (`.github/workflows/release.yml`)

```text
Push de tag (ex: v1.1.0)
        │
        ▼
GitHub Actions (windows-latest)
        │
        ├── scripts/generate-icon.ps1  → gera assets/icon.ico (multi-resolução)
        ├── scripts/build.ps1          → injeta versão e compila dist/Tekla.exe via csc.exe
        ├── Extrai seção correspondente do CHANGELOG.md
        └── Publica GitHub Release com Tekla.exe + SHA-256
        │
        ▼
Tekla.exe no Windows do usuário
        │
        ├── Consulta /repos/rfpolachini/tekla/releases/latest
        ├── Exibe notificação nativa do Windows + banner na janela
        └── Baixa, valida PE, substitui o .exe em %Temp% e reinicia com --updated
```

---

## 4. Segurança da Atualização Automática

1. A comunicação com `api.github.com` e `generativelanguage.googleapis.com` utiliza HTTPS com **TLS 1.2** obrigatório.
2. Antes de substituir o executável atual, o `UpdateService` verifica:
   - Permissão de escrita no diretório do `Tekla.exe`;
   - Tamanho mínimo do arquivo baixado (`> 10 KB`);
   - Assinatura binária PE válida (`0x4D 0x5A` — `MZ`), evitando substituição por páginas de erro HTML.
3. Os arquivos temporários de atualização em `%Temp%\Tekla_update` são removidos automaticamente após o reinício.
