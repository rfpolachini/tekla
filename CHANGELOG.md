# Changelog

Todas as alterações relevantes do **Tekla** são documentadas neste arquivo único.
O formato segue o padrão [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/) e o versionamento segue [SemVer](https://semver.org/lang/pt-BR/).

---

## [1.0.5] - 2026-12-19

### Corrigido
- **Erro `HTTP 403` ao verificar atualizações no GitHub:** a consulta principal agora usa o redirecionamento direto de `github.com/{repo}/releases/latest` (sem o limite de 60 requisições/hora por IP compartilhado da API REST `api.github.com`), mantendo as notas de lançamento como enriquecimento opcional.

---

## [1.0.4] - 2026-12-19

### Corrigido e Melhorado
- **Correção definitiva de "Tempo esgotado ao conectar no Gemini":** removido o uso de `StreamReader.EndOfStream` que travava a leitura do fluxo SSE no .NET Framework 4.x do Windows, substituído por leitura assíncrona com buffer reduzido e cancelamento limpo.
- **Timeout rápido (12s) com fallback automático:** se o streaming travar por proxy/antivírus ou o modelo principal demorar, o Tekla tenta automaticamente via POST direto e alterna para o modelo reserva mais rápido em vez de travar 30s.
- **Prioridade para modelos estáveis:** o ranking automático agora prioriza modelos estáveis de produção sobre versões `preview`/`exp` (que frequentemente sofrem lentidão na camada gratuita).
- **Novo botão "Testar mais rápido" nas Configurações:** testa em paralelo os modelos disponíveis na sua chave, mede o tempo real de resposta e fixa automaticamente o mais veloz.

---

## [1.0.3] - 2026-12-19

### Performance e Melhorias
- **Desativação / redução do modo de pensamento interno (`thinkingConfig`):** modelos Gemini recentes executavam raciocínio interno longo por padrão antes de responder; o Tekla agora envia `thinkingLevel: MINIMAL` (Gemini 3.x/4.x) ou `thinkingBudget: 0` (Gemini 2.5) com proteção automática caso algum modelo não aceite o parâmetro — reduzindo drasticamente o tempo de resposta.
- **Streaming em tempo real (`streamGenerateContent` via SSE):** as palavras agora aparecem progressivamente na tela conforme são geradas, no estilo máquina de escrever, sem esperar o texto inteiro terminar.
- **Seleção de modelo focada em velocidade + seletor nas Configurações:** prioriza modelos leves e rápidos (`Flash-Lite` / `Flash`), impede a escolha acidental de modelos pesados de raciocínio (`Pro`, `Carbon`, `Neon`) e adiciona o controle **Velocidade da IA** (*Ultrarrápido* ou *Equilibrado*) nas Configurações.
- **Otimizações de rede no Windows** (`Expect100Continue = false`, `UseNagleAlgorithm = false`) e exibição do **tempo de resposta** no rodapé (`Pronto · 0,8s`, com o nome do modelo no tooltip).

---

## [1.0.2] - 2026-12-10

### Melhorado
- **Campo de resultado somente leitura:** a área de resultado/tradução agora fica bloqueada para digitação (permitindo apenas visualizar, selecionar e copiar) e redireciona o cursor automaticamente para o campo de escrita caso clicada vazia.
- **Separação visual mais clara entre entrada e saída:** o campo superior passa a se chamar **Escreva aqui** com destaque de borda ao focar, enquanto o campo inferior ganha fundo diferenciado e rótulo **Resultado · pronto para copiar** (ou **Tradução · pronta para copiar**).
- **Limpeza unificada e automática:** o botão **Limpar** limpa entrada, resultado, ajuste fino e histórico de uma só vez; apagar todo o texto superior também limpa automaticamente o resultado antigo, e o novo atalho **`Ctrl + L`** limpa tudo pelo teclado.

---

## [1.0.1] - 2026-12-09

### Corrigido
- **Erro `HTTP 404` com chaves novas do Gemini:** o Google descontinuou o acesso aos antigos endpoints `gemini-2.5-flash` para novas chaves. O Tekla agora usa os modelos atuais (`gemini-3.8-flash` / `gemini-3.5-flash-lite`) e conta com **autodescoberta automática via `/v1beta/models`** — ao testar a chave ou detectar qualquer `404`, ele seleciona automaticamente os melhores modelos rápidos ativos na sua conta.
- Mensagens de erro da API do Gemini agora exibem o detalhe retornado pelo servidor para facilitar diagnósticos.

---

## [1.0.0] - 2026-12-08

### Adicionado
- **Interface minimalista inspirada em máquina de escrever contemporânea** com dois temas nativos: **Papel (Claro)** e **Grafite (Escuro)**.
- **Atalho global configurável** (`Ctrl + Alt + Espaço` por padrão) com abertura flutuante instantânea sobre qualquer aplicativo do Windows.
- **Modo Reescrever PT-BR** com 4 tons rápidos (*Profissional leve*, *Mais direto*, *Mais leve* e *Só corrigir*) e perfil de estilo permanente editável nas Configurações.
- **Barra de ajuste incremental** para refinar o resultado em linguagem natural (*"mais curto"*, *"tira o olá"*, *"mais firme"*) com **histórico de versões (`‹ 1/N ›`)** para voltar facilmente.
- **Modo Traduzir EN ↔ PT-BR** com detecção automática de idioma, seleção direta (`PT → EN` / `EN → PT`) e registro *Natural* ou *Mais formal*.
- **Integração com a API gratuita do Google Gemini** (`gemini-2.5-flash`) com **fallback automático para `gemini-2.5-flash-lite`** em caso de limite temporário.
- **Fluxo de configuração inicial (onboarding)** com teste de chave da API em 1 clique.
- **Ícone na bandeja do Windows** com menu rápido, instância única e opção (desmarcada por padrão) de iniciar com o Windows.
- **Atualizador automático via GitHub Releases** com verificação silenciosa em segundo plano, notificação nativa do Windows e atualização em 1 clique.
- **Automação CI/CD no GitHub Actions** para compilar `Tekla.exe` na nuvem e publicar Releases a cada nova tag.
