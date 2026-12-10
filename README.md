# Tekla

**Reescrita em Português do Brasil (profissional leve) e tradução EN ↔ PT com um único atalho no Windows.**

[![Última Versão](https://img.shields.io/github/v/release/rfpolachini/tekla?label=vers%C3%A3o&color=C8553D&style=flat-square)](https://github.com/rfpolachini/tekla/releases/latest)
[![Plataforma](https://img.shields.io/badge/plataforma-Windows%2010%20%2F%2011-1C1B18?style=flat-square)](https://github.com/rfpolachini/tekla/releases/latest)
[![Licença](https://img.shields.io/badge/licen%C3%A7a-MIT-5E594F?style=flat-square)](LICENSE)

> Inspirado na clareza tátil de uma **máquina de escrever contemporânea**: abre em milissegundos sobre qualquer aplicativo, entende textos digitados rápido, reescreve em tom profissional leve (sem engessar) e copia pronto para enviar.

<p align="center">
  <img src="assets/preview-ui.jpg" alt="Interface do Tekla no Windows" width="460" />
</p>

---

## Download

Baixe o executável único (**~130 KB**, sem instalador e sem dependências externas):

- **[Baixar Tekla.exe (última versão)](https://github.com/rfpolachini/tekla/releases/latest/download/Tekla.exe)**
- [Ver todas as versões e notas de lançamento](https://github.com/rfpolachini/tekla/releases)

> **Dica de instalação limpa:** salve o `Tekla.exe` em uma pasta do seu usuário (por exemplo, `Documentos\Apps\Tekla\Tekla.exe`) e dê dois cliques para abrir. Isso permite que as **atualizações automáticas em 1 clique** funcionem sem pedir permissão de administrador.

---

## Principais Recursos

- **Atalho global instantâneo (`Ctrl + Alt + Espaço`)** — abre a janela flutuante sobre WhatsApp, Slack, Teams, e-mail ou navegador (atalho configurável).
- **Reescrever PT-BR (Profissional leve)** — entende abreviações, digitação rápida e frases soltas, entregando português impecável e natural.
- **Ajuste fino em 1 clique** — alterne entre *Profissional leve*, *Mais direto*, *Mais leve* ou *Só corrigir*, ou escreva um ajuste rápido (*"mais curto"*, *"sem olá"*) mantendo histórico para voltar versões (`‹ 1/3 ›`).
- **Tradução natural EN ↔ PT-BR** — detecção automática de idioma (ou seleção direta `PT → EN` / `EN → PT`) com opção de registro *Natural* ou *Mais formal*.
- **Seu estilo salvo** — personalize regras permanentes de escrita nas Configurações.
- **Dois temas minimalistas** — **Papel (Claro)** e **Grafite (Escuro)**.
- **Atualizações automáticas via GitHub Releases** — notificação nativa na bandeja do Windows sempre que sair versão nova, com download e reinício em 1 clique.

---

## Atalhos de Teclado

| Atalho | Ação |
| :--- | :--- |
| `Ctrl + Alt + Espaço` | Abrir ou recolher o Tekla (configurável) |
| `Enter` | Melhorar / traduzir o texto imediatamente |
| `Shift + Enter` | Inserir nova linha no campo de texto |
| `Ctrl + Enter` | Copiar o resultado (e recolher a janela) |
| `Ctrl + L` | Limpar texto de entrada, resultado e histórico |
| `Ctrl + Tab` | Alternar entre *Reescrever PT-BR* e *Traduzir EN ↔ PT* |
| `Esc` | Voltar das Configurações ou recolher para a bandeja |

---

## Documentação Viva

Toda a documentação do projeto é mantida em documentos únicos, sempre atualizados no mesmo lugar:

| Documento | Conteúdo |
| :--- | :--- |
| [CHANGELOG.md](CHANGELOG.md) | Histórico completo de todas as versões publicadas |
| [docs/GUIA_DE_USO.md](docs/GUIA_DE_USO.md) | Passo a passo: chave grátis do Gemini, estilo pessoal, atalhos e atualizações |
| [docs/ARQUITETURA.md](docs/ARQUITETURA.md) | Estrutura do código, build nativo Windows, privacidade e fluxo de auto-update |
| [docs/ROADMAP.md](docs/ROADMAP.md) | Melhorias planejadas e entregas concluídas |

---

## Compilação Local (Desenvolvimento)

O Tekla compila usando **apenas o compilador .NET nativo do Windows** — nenhuma instalação adicional é necessária:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build.ps1
```

O executável é gerado em `dist/Tekla.exe`.
