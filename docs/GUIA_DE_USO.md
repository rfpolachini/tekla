# Guia de Uso — Tekla

Este é o documento vivo de uso do **Tekla**. Sempre que novos recursos forem lançados, este guia será atualizado diretamente aqui.

---

## 1. Instalação (sem instalador)

1. Baixe a versão mais recente em [Releases](https://github.com/rfpolachini/tekla/releases/latest).
2. Mova o arquivo `Tekla.exe` para uma pasta do seu usuário, por exemplo:
   `C:\Users\SeuUsuario\Documentos\Apps\Tekla\Tekla.exe`
   *(Evite `C:\Program Files`, pois o Windows bloqueia a substituição automática do executável sem permissão de administrador.)*
3. Dê dois cliques em `Tekla.exe`.
4. Na primeira vez, se o Windows SmartScreen exibir um aviso por ser um app independente sem certificado comercial, clique em **Mais informações → Executar assim mesmo**.

---

## 2. Configurar a Chave Gratuita do Google Gemini

O Tekla usa a API gratuita do Google Gemini — **não exige cartão de crédito**.

1. Na tela inicial do Tekla, clique em **Abrir Google AI Studio ↗** (ou acesse `https://aistudio.google.com/apikey`).
2. Faça login com sua conta Google e clique em **Create API key**.
3. Copie a chave gerada, cole no Tekla e clique em **Testar e começar**.

### Restrições e Privacidade do Plano Gratuito
- **Onde fica sua chave:** salva apenas localmente em `%AppData%\Tekla\config.json` (nunca vai para o GitHub).
- **Cota gratuita e autodescoberta de modelos:** o Google aplica limites por minuto e por dia (visíveis em *Rate Limits* no AI Studio). O Tekla detecta automaticamente os modelos rápidos mais recentes ativos na sua conta (ex.: `gemini-3.8-flash` e `gemini-3.5-flash-lite`) e faz troca automática para um modelo reserva em caso de limite temporário ou atualização da API.
- **Privacidade:** no nível gratuito da API do Gemini (fora da Europa), o Google pode usar textos enviados para melhorar os modelos. **Evite enviar senhas, dados bancários, CPFs ou informações sigilosas.**

---

## 3. Fluxo Rápido no Dia a Dia

O Tekla foi desenhado para funcionar em menos de 3 segundos sem tirar as mãos do teclado:

1. Em qualquer app (WhatsApp, Slack, Teams, e-mail), aperte **`Ctrl + Alt + Espaço`**.
2. Cole (`Ctrl + V`) ou digite o texto rapidamente do jeito que vier na cabeça.
3. Aperte **`Enter`** — o Tekla entende o contexto e reescreve em **Profissional leve**.
4. Se quiser ajustar:
   - Clique em outro tom (**Mais direto**, **Mais leve**, **Só corrigir**); ou
   - Digite um pedido rápido na barra inferior (ex.: *"deixa mais curto"*, *"tira a saudação"*) e aperte **`Enter`**.
   - Use as setinhas **`‹ 1/2 ›`** no canto do resultado para comparar ou voltar à versão anterior.
5. Aperte **`Ctrl + Enter`** (ou clique no botão terracota **Copiar**) — o texto vai para a área de transferência e a janela recolhe automaticamente para você colar (`Ctrl + V`) onde estava.
6. Para começar um texto do zero, clique em **Limpar** no topo do campo **Escreva aqui** (ou aperte **`Ctrl + L`**) — ele limpa a entrada, o resultado e o histórico de uma vez. *(A área de resultado fica bloqueada para digitação, evitando escrever no lugar errado.)*

---

## 4. Tradução EN ↔ PT-BR

- Clique na aba **Traduzir EN ↔ PT** (ou aperte **`Ctrl + Tab`**).
- No modo **Automático**, o Tekla identifica se você colou português ou inglês, exibe a direção detectada (`PT → EN` ou `EN → PT`) e entrega uma tradução natural de trabalho.
- Você também pode travar a direção (`PT → EN` ou `EN → PT`), alternar entre **Natural** e **Mais formal**, e usar a mesma barra de ajuste fino na tradução.

---

## 5. Personalizar Estilo, Atalho e Tema

Clique no ícone de engrenagem **`⚙`** no topo direito (ou com o botão direito no ícone do Tekla perto do relógio → **Configurações**):

- **Seu estilo padrão em PT-BR:** edite as instruções fixas que guiam todas as reescritas (ex.: evitar certas palavras, preferência por frases mais curtas, uso de pontuação).
- **Velocidade da IA:** escolha entre **Ultrarrápido** *(padrão)* ou **Equilibrado**, ou clique em **Testar mais rápido** para o Tekla medir o tempo real dos modelos disponíveis na sua chave e fixar automaticamente o mais veloz. No rodapé da janela, o Tekla mostra o tempo de cada resposta (ex.: `Pronto · 0,8s`); passando o mouse por cima, você vê qual modelo respondeu.
- **Atalho global:** clique em **Alterar** e pressione a combinação desejada (ex.: `Ctrl + Alt + Espaço`, `Alt + Q`, `Ctrl + Shift + T`).
- **Aparência:** escolha entre **Papel (Claro)** e **Grafite (Escuro)** com aplicação imediata.
- **Iniciar com o Windows:** desmarcado por padrão; ative apenas se quiser que o Tekla já abra discretamente na bandeja ao ligar o PC.

---

## 6. Atualizações Automáticas

- O Tekla verifica discretamente o repositório `rfpolachini/tekla` no GitHub ao iniciar e a cada 4 horas (você também pode clicar com o botão direito no ícone da bandeja → **Verificar atualizações**).
- Quando uma nova versão for publicada:
  1. Uma **notificação do Windows** aparece na bandeja e um ponto terracota surge no ícone.
  2. Clique na notificação (ou no banner no topo da janela) e selecione **Atualizar agora**.
  3. O Tekla baixa o novo `Tekla.exe`, valida o arquivo, faz a troca e reinicia automaticamente — mantendo sua chave da API e preferências intactas.
