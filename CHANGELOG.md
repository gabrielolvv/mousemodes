# Novidades do MouseModes

**Português** · [English](CHANGELOG.en.md)

Cada versão tem uma seção `## X.Y.Z`, aqui e no `CHANGELOG.en.md`. A Release do GitHub usa a seção da própria versão
dos dois arquivos como texto, primeiro em português e depois em inglês.

## Próxima versão

### Novidades

- **Checagem antes de jogar:** a linha do monitor na tela inicial agora resume o que pode atrapalhar o jogo: monitor
  abaixo da taxa máxima, notebook na bateria ou programa pesando no processador. Com tudo em ordem, diz "Pronto para
  jogar"; Wi-Fi e driver de vídeo com mais de 12 meses aparecem só como dica. **Ver** abre os detalhes, com o que fazer
  em cada um, e **Verificar de novo** lê tudo outra vez. Se o único problema for o monitor, o botão que ajusta a taxa
  com um clique continua ali. O app só lê o Windows, não envia nada, e não mede os programas com um jogo aberto.

### Correções

- **Diagnóstico:** em "Windows para jogos", um conselho comprido não passa mais por baixo da etiqueta de estado.

## 1.31.0

### Novidades

- **Anotação na partida:** no Raio-X de uma partida do histórico, um campo logo abaixo da data guarda uma nota curta
  ("troquei o mouse", "servidor de SP"). Ela é gravada com Enter, ao sair do campo e ao fechar a janela, e aparece no
  fim da linha da partida em Partidas anteriores, no cartão Antes e depois (das duas partidas) e numa coluna nova, no
  fim da planilha.

## 1.30.0

### Novidades

- **Comparar duas partidas quaisquer:** em Partidas anteriores, escolha duas com Ctrl + clique (ou Shift + setas) e o
  **Abrir** vira **Comparar**. Ele abre o Raio-X da mais nova com o Antes e depois contra a outra, de qualquer data e
  até de outro jogo (o cabeçalho do cartão diz qual). Uma ficou como antes: a comparação é com a anterior do mesmo
  jogo. As duas escolhidas continuam escolhidas quando chega uma partida nova.

## 1.29.0

### Novidades

- **Tendência por jogo:** em Partidas anteriores, filtrando um jogo com pelo menos duas partidas medidas, aparece um
  gráfico do FPS médio (linha) e do 1% low (faixa) partida a partida, das últimas 30, da mais antiga para a mais nova.
  Passar o mouse mostra a data e os números de cada uma. A lista fica logo abaixo, um pouco mais curta.
- **Queda no aviso do fim da partida:** se a partida ficou 15% ou mais abaixo do FPS habitual do jogo (a mediana das
  últimas 10 partidas dele com o mesmo limite de FPS, a partir de 3), o aviso do Raio-X diz isso na primeira linha.

## 1.28.0

### Novidades

- **Atalho para o Raio-X:** em Configurações → Geral, abaixo do atalho de trocar de modo, um segundo atalho opcional
  abre o Raio-X da última partida de qualquer programa, sem passar pela bandeja. Começa sem nenhum. Os dois campos não
  aceitam a mesma combinação, e se outro programa já usa a escolhida, o app avisa. Sem partida ainda, o atalho diz
  quando o Raio-X aparece.

## 1.27.1

### Correções

- **Campo do atalho:** Shift+Tab sai do campo para o anterior, em vez de ficar preso nele com o aviso "Use Ctrl ou
  Alt". Alt+F4 fecha a janela, em vez de virar o atalho de troca de modo (o que tiraria o Alt+F4 de todos os
  programas); um config com Alt+F4 gravado deixa de ser aceito.
- **Exportar planilha:** exportar por cima de um arquivo aberto no Excel avisa que não deu e mantém o arquivo antigo
  inteiro, sem deixar um `.tmp` na pasta. O separador é sempre o da região do Windows, mesmo quando também é a vírgula
  decimal (os números vão entre aspas), para o Excel não deslocar as colunas.
- **Configuração guiada:** desligar o PC ou sair da conta com o assistente aberto não conta mais como Pular: ele aparece
  de novo na próxima vez.
- **Partidas anteriores:** uma partida que termina com a janela aberta não troca mais a seleção; a partida escolhida
  continua selecionada (e o Abrir abre ela).
- **Barras de rolagem:** um Alt+Tab no meio do arraste da barra não a deixa mais seguindo o mouse depois.
- **Processador freado:** o trecho começa onde a primeira leitura freada começou a medir, uns 3 s antes do que era
  mostrado. Vale para o gráfico da partida, para o "aos N min" dos trechos e para a causa das travadinhas.

## 1.27.0

### Novidades

- **Filtro por jogo nas partidas:** em Partidas anteriores, o botão acima da lista abre a lista dos jogos do histórico,
  com quantas partidas cada um tem, e mostra só o escolhido. A linha de baixo diz quantas aparecem de quantas há, e
  **Exportar planilha** salva só as do jogo filtrado, com o nome dele no arquivo. **Apagar o histórico** continua
  apagando todas, e a pergunta antes diz isso.

## 1.26.0

### Novidades

- **Exportar as partidas numa planilha:** em Partidas anteriores, o botão **Exportar planilha** salva todas as partidas
  guardadas num arquivo CSV, uma por linha, da mais antiga para a mais nova. A planilha traz a data, o jogo, a duração,
  o FPS médio, o 1% e o 0,1% low, as travadinhas (total e por hora), o ping, o jitter, a perda, o processador e os
  ajustes que valiam em cada partida. O separador e a vírgula decimal seguem a região do Windows, para o Excel abrir
  certo com dois cliques. A janela ficou um pouco mais larga para os três botões caberem.

## 1.25.0

### Novidades

- **Ping no Antes e depois:** o gráfico da comparação ganhou uma faixa de ping embaixo do FPS, com as mesmas cores
  (esta partida em laranja, a anterior em cinza tracejado). Passar o mouse mostra o FPS e o ping das duas naquele
  trecho. Cada faixa só aparece quando as duas partidas têm aquela medida: com a rede desligada numa delas, fica só o
  FPS; sem a permissão do Caça-travadinhas numa delas, fica só o ping.

## 1.24.0

### Novidades

- **Menu da bandeja mais curto:** de 17 itens para 11. As cinco ferramentas (polling rate, teste de clique, teste de
  mira e DPI, DPI real e conversor de sensibilidade) ficam em **Ferramentas do mouse**, e o Diagnóstico e o Procurar
  versão nova, em **Manutenção**. Abrir, os modos, a troca sozinha, as partidas, as Configurações, o Idioma / Language e
  o Sair continuam no primeiro nível.

## 1.23.0

### Novidades

- **Gráfico no Antes e depois:** no Raio-X, quando a partida anterior do mesmo jogo também tem o gráfico, o cartão Antes
  e depois mostra o FPS das duas no mesmo eixo de minutos: esta partida em laranja e a anterior em cinza tracejado.
  Passar o mouse mostra os dois números daquele trecho. Partidas de versões antigas, sem o gráfico, continuam só com os
  números.

## 1.22.0

### Novidades

- **Primeira configuração guiada:** numa instalação nova, a primeira vez que a janela abre aparece um passo a passo
  curto. Ele explica os dois modos, ajusta o mouse do Performance (velocidade, aceleração e o DPI, com um botão para
  medir), liga a troca sozinha com os jogos instalados que o app encontrar e escolhe o atalho, o iniciar com o Windows e
  os avisos. Nada muda antes de Concluir, e Pular deixa tudo como está. Quem atualiza não vê o assistente; dá para abrir
  de novo em Configurações → Geral.
- **Chaves pelo teclado:** as chaves liga/desliga agora viram com a barra de espaço.

## 1.21.0

### Novidades

- **Copiar a partida:** o Raio-X ganhou um botão Copiar, ao lado do Fechar. Ele põe a partida na área de transferência
  como imagem e como texto ao mesmo tempo: no Discord cola a imagem (jogo, duração, FPS médio, 1% low, travadinhas, o
  gráfico, a rede e o processador, nítida em 2x); num bloco de notas cola o texto. Os nomes dos programas em segundo
  plano não entram.

## 1.20.0

### Novidades

- **Gráfico da partida no Raio-X:** um cartão novo, "A partida no tempo", mostra o FPS médio e o 1% low ao longo da
  partida, o ping logo abaixo, as travadinhas e as perdas marcadas no momento em que aconteceram e os trechos com o
  processador freado. Passando o mouse, aparece o minuto com o FPS e o ping daquele ponto. O gráfico fica guardado no
  histórico; partidas gravadas antes desta versão abrem sem ele.

## 1.19.0

### Novidades

- **Atalho em teclas nos Ajustes:** o campo do atalho mostra a combinação como teclas desenhadas, iguais às da janela
  principal. Continua do mesmo jeito: clique ou Tab, aperte a combinação nova; Esc cancela.

### Correções

- **Tela baixa ou escala alta:** quando a janela não cabe e passa a rolar, a barra de rolagem é a barra fina do tema,
  e não mais a calha escura do Windows.
- **Raio-X com a comparação numa tela de 1080 px:** a nota do fim e o botão Fechar ficavam fora da rolagem e não
  apareciam. Agora a rolagem vai até eles.
- **Histórico:** sem o espaço vazio entre "3 partidas guardadas." e os botões.
- **Ajustes, página Dia a dia:** cabe inteira, sem uma rolagem de poucos pixels.

## 1.18.0

### Novidades

- **Visual novo, mais limpo e moderno:** fundo grafite, a cor do modo sólida (laranja no Performance, azul no Dia a
  dia), sem brilho neon, texto sem caixa alta e números em Bahnschrift. A troca de modo virou um fade curto, sem passar
  por cores misturadas.
- **Ajustes em grupos:** as opções de cada página ficam em cartões, com uma barra de rolagem fina, e o Salvar fica na cor
  da página aberta.
- **Raio-X em cartões:** FPS médio, 1% low e travadinhas no topo; programas, travadinhas, processador, rede e o antes e
  depois em cartões separados, com a variação de cada número em verde ou vermelho.
- **Menu da bandeja escuro**, combinando com as janelas.
- Diagnóstico, histórico, confirmação e as ferramentas de mouse (polling, clique, mira, DPI, sensibilidade) no mesmo
  visual. O Registro do Diagnóstico quebra as linhas em vez de cortar o texto.

## 1.17.0

### Novidades

- **Vigiar o mouse** (Ajustes → Performance, ligado por padrão): se outro programa religar a aceleração, mudar a
  velocidade ou a rolagem durante o Performance, o app aplica de novo o mouse do modo em até 3 s e avisa o que mudou e
  qual programa de mouse aberto pode ter sido (G HUB, Synapse, iCUE...). Se continuar mudando (3 vezes em 10 min), ele
  para de brigar até a próxima troca de modo. Com as notificações silenciadas no Performance, o aviso aparece ao sair
  dele. No Dia a dia não vigia.

## 1.16.0

### Novidades

- **Partidas anteriores** (ícone da bandeja): o Raio-X de cada partida fica guardado neste PC (as últimas 100), e o
  "Raio-X da última partida" continua lá depois de fechar o app. Cada relatório compara com a partida anterior do mesmo
  jogo, em FPS médio, 1% low, travadinhas por hora, ping, perda e processador freado, e diz quais ajustes do app
  mudaram entre uma e outra: dá para ver se ligar o segundo plano calmo ou o limite de FPS ajudou de verdade. Liga e
  desliga em Ajustes → Privacidade; a lista tem o botão para apagar tudo.

## 1.15.0

### Novidades

- **Aviso de linha ampla na lista de jogos** (Ajustes → Jogos): cada linha vale como começo do nome do processo, e uma
  linha como `s` ou `cod` também pega o Steam, o Spotify ou o VS Code (`Code.exe`). Com eles abertos, o Performance
  ligava sozinho e eles ganhavam prioridade alta. Agora incluir uma linha assim pede confirmação, dizendo o que mais ela
  pega, e as que já estão na lista aparecem como AMPLO.

## 1.14.0

### Novidades

- **Caça-travadinhas em Vulkan e OpenGL**: jogos que não usam o DirectX (Minecraft Java, Doom, os que rodam em
  Vulkan) passam a ter FPS, 1% low e travadinhas no Raio-X. Os quadros são lidos nos eventos de apresentação do
  driver de vídeo, como o PresentMon faz; a hora de cada um é um pouco menos precisa que a do DirectX, e o relatório
  avisa quando foi assim. Jogos em DirectX continuam lidos como antes. Ainda sem teste num jogo de verdade: o
  `tools/frame-driver-check.ps1` faz esse teste.

## 1.13.0

### Novidades

- **Culpado por núcleo** (Caça-travadinhas): além de quem usa 20% do processador inteiro, o Raio-X agora aponta o
  programa que, na hora da travadinha, subiu para quase um núcleo inteiro bem acima do próprio uso na partida (ou
  abriu no meio já ocupando um núcleo). Num processador de 16 threads, um núcleo inteiro é só 6% do todo e passava
  despercebido. Quem pesa o tempo todo, como o navegador, não vira causa de toda travadinha.
- **Medidor de polling e teste de clique mais precisos**: o mouse passa a ser lido numa thread própria, de prioridade
  alta, que marca a hora de cada leitura assim que o Windows a entrega. Antes a hora era a de quando a tela chegava na
  leitura, e uma pausa da tela (a checagem de jogos, um redesenho) inflava a variação do polling ou acusava clique
  duplo que não existiu.

## 1.12.0

### Novidades

- **Processador na partida** (Raio-X): velocidade média em relação à nominal e os trechos em que o processador foi
  freado por calor, limite de energia ou bateria. As travadinhas nesses trechos ganham essa causa.

### Correções

- **Caça-travadinhas**: o momento de cada travadinha saía errado (o relógio dos quadros era lido na unidade errada),
  então a tela de carregamento entrava na conta e nenhuma travadinha ganhava causa. Agora o tempo e as causas saem
  certos, e só os quadros do jogo ficam na memória.
- **Desligar ou sair da conta no Performance** volta o Windows ao Dia a dia (mouse, plano, USB e modo de energia), e,
  se o Windows encerrar o app no meio, a próxima abertura termina de desfazer. Cancelar o desligamento não deixa mais
  a tecla Windows e as notificações sem o ajuste do Performance.
- **Salvar os Ajustes** não desfaz mais mudanças de mouse feitas no Windows, não volta ao Performance quando você
  escolheu o Dia a dia com o jogo aberto e não desfaz a Troca automática mudada pela bandeja.
- **Desinstalar** tira o limite de FPS gravado no driver, devolve o modo de energia e a resolução, apaga as cópias de
  plano de energia que o app criou e tira a permissão do Caça-travadinhas que o app deu.
- **Limite de FPS**: o AUTO acompanha a taxa do monitor quando ela muda; vai para o executável que o jogo usa de
  verdade (FiveM, Valorant, Fortnite); nunca pede administrador sozinho; e o app só pede administrador para o mesmo
  arquivo que está rodando, com as bibliotecas das placas carregadas só da pasta do Windows.
- **Windows preservado**: a rolagem "uma tela de cada vez", a suspensão de USB e o plano de energia de antes voltam
  como estavam; jogos com nome genérico ("Game.exe") não confundem mais processos do Windows com jogo; e a tecla
  Windows não fica presa ao trazer o jogo para a frente com Win+número.
- **Segundo plano calmo** devolve a prioridade de programas abertos por um programa acalmado através de um
  intermediário que já fechou.
- **Atualização sozinha** confere o instalador de novo na hora de rodar.
- **Telas em notebook com escala alta**: janelas que não cabem rolam, sem esconder botões, e o texto das opções não
  corta mais.

## 1.11.0

### Novidades

- **Limite de FPS por jogo** (Ajustes → Jogos, beta): grava o limite no limitador do driver da placa (NVIDIA ou Intel
  Arc), com AUTO = taxa do monitor menos 3. Gravado ao salvar os Ajustes, relido para confirmar e válido da próxima
  vez que o jogo abrir. Ainda sem teste numa placa NVIDIA de verdade: o `tools/fps-cap-check.ps1` faz esse teste.
- **Modo de energia no notebook**: com o plano Equilibrado no Performance, o modo de energia do Windows vai para
  Melhor desempenho na tomada e volta ao sair (e ao abrir de novo, se o app cair). Quando o PC não aceita o Alto
  desempenho ou o Desempenho máximo, o app agora fica no Equilibrado com Melhor desempenho em vez de só avisar. E
  avisa quando um jogo abre na bateria.

## 1.10.0

### Novidades

- **Caça-travadinhas** (Raio-X da partida; Ajustes → Geral → Permitir): o FPS médio, o 1% low e as travadinhas da
  partida, cada uma com o que se destacou na hora (processador, disco ou internet), ou o aviso de que pode ser do
  próprio jogo. Lê os eventos de Present do DirectX 9 ao 12 pelo rastreamento do Windows, sem entrar no jogo. Precisa
  de uma permissão única: o botão Permitir põe a conta no grupo "Performance Log Users" (pede o administrador uma vez)
  e vale depois de sair e entrar de novo.

## 1.9.0

### Novidades

- **Privacidade** (Ajustes → Privacidade): uma página nova junta tudo o que sai do PC (a consulta de versão nova e o
  ping do Raio-X da rede) e como desligar. As duas chaves de versão nova saíram da página Geral para lá, e entrou a
  chave "Medir a rede no Raio-X": desligada, o app não manda nenhum ping. O instalador mostra o mesmo aviso antes de
  instalar.

## 1.8.0

### Novidades

- **Resolução por jogo** (Ajustes → Jogos → Configurações próprias): escolha 1280×960, 1440×1080, 1024×768 ou
  1280×1024 para um jogo, e o monitor principal vai para ela, na maior taxa que aceita, com o jogo aberto no
  Performance. Ao fechar o jogo, sair do Performance ou fechar o app, volta à de sempre. A troca não é gravada no
  Windows (reiniciar também desfaz) e, se o app travar, ele desfaz ao abrir de novo. Se o monitor não aceitar a
  resolução, nada muda e o motivo fica no Diagnóstico.

## 1.7.1

### Correções

- Atualização sozinha: quem deixa o Performance ligado sem jogo aberto é avisado de que a versão nova já foi baixada e
  instala ao sair dele (antes ela esperava em silêncio, para sempre). A checagem automática não baixa nada com jogo
  aberto. Uma cópia solta do exe (fora da pasta instalada) só avisa, em vez de instalar em outra pasta todo dia. Se a
  instalação falhar com o app antigo ainda aberto, a janela não abre sozinha.
- Segundo plano calmo: um jogo aberto por um processo do meio (o bootstrapper do anti-cheat, o launcher da EA ou da
  Rockstar) a partir da Steam acalmada também volta ao Normal, mesmo que o processo do meio já tenha fechado; antes
  ele podia ficar abaixo do normal. Um programa acalmado que entra na lista de jogos volta ao normal na hora. A
  prioridade original não é mais devolvida a outro processo que reaproveitou o PID do jogo.
- Raio-X da rede: uma queda única e longa (ex.: 30 s sem internet) não sai mais como "rede estável". Perda de pacotes
  sem pico não aparece mais como "0 picos". O Wi-Fi caindo no meio da partida conta como problema local, e o fim da
  partida não trava mais a bandeja quando a rede não responde. Quem estava em atividade na hora do pico aparece como
  "lia/gravava": esses bytes são de disco, e o Windows não os separa da rede por programa.
- Raio-X da partida: uma checagem fora do ritmo (ao salvar os Ajustes) não infla mais o pico de processador. Um
  relatório maior que a tela (escala do Windows alta) rola.
- Medidor de polling, teste de clique e DPI real abertos ao mesmo tempo não roubam mais o mouse um do outro, e fechar
  um não desliga os outros. Na área de trabalho remota e em máquina virtual, o movimento absoluto não é mais somado
  como contagem do sensor.
- DPI real: trocar o DPI do mouse zera as medições; o valor só é guardado com duas ou mais medições que batem entre
  si; alt-tab no meio do arrasto termina a medição; fechar o app com a tela aberta também guarda. O conversor passa a
  mostrar o DPI informado na medição, sem sobrescrevê-lo ao fechar.

## 1.7.0

### Novidades

- **Raio-X da rede** (no Raio-X da partida): durante a partida, um ping por segundo ao roteador e ao 1.1.1.1
  (Cloudflare), numa thread própria e sem administrador. No fim, o relatório mostra ping, jitter e perda, os três
  piores picos (ex.: aos 23 min, 210 ms por 3 s) e de onde vieram: do Wi-Fi ou da sua rede, quando o roteador também
  piorou, ou da internet, quando até o roteador estava tudo bem. Aponta também quem usava muitos dados na hora (ex.:
  OneDrive com 120 MB). Com uma VPN ligada, mede o roteador da placa de verdade e avisa que os picos podem vir dela.
  Se o roteador não responde a ping, diz que não dá para separar Wi-Fi de internet.
- **DPI real do mouse** (conversor de sensibilidade → Medir o DPI real, ou ícone da bandeja → Medir o DPI real): com
  uma régua na mesa, você arrasta o mouse 10 cm e o app conta as leituras do sensor pelo Raw Input. Mostra o DPI de
  verdade, a diferença para o anunciado (ex.: 800 no programa do mouse, 763 na régua, 4,6% a menos) e quanto as
  medições variaram. O conversor passa a mostrar a volta (cm/360) com o DPI real enquanto o mouse estiver naquele DPI.

## 1.6.0

### Novidades

- **Núcleos certos** (Ajustes → Turbo → Segundo plano calmo): nos processadores Intel híbridos (12ª geração ou mais
  nova), os programas acalmados também vão para os núcleos de eficiência (E), e os de desempenho (P) ficam livres para
  o jogo, como no Process Lasso. Usa os CPU sets do Windows, o jeito brando (não é afinidade), sem administrador, e
  desfaz ao sair do Performance, no alt-tab e depois de um travamento. O jogo não é mexido. Nos outros processadores
  nada muda.

### Correções

- Segundo plano calmo: o Windows passa a prioridade abaixo do normal para o que um programa acalmado abre. Um jogo
  aberto pela Steam acalmada nascia com prioridade baixa (e, com a prioridade alta ligada, voltava a ela ao sair do
  Performance), e abas novas do navegador ficavam abaixo do normal depois. Agora o jogo volta ao normal na hora, e o
  resto volta junto com o programa que o abriu.

## 1.5.0

### Novidades

- **Atualiza sozinho** (Ajustes → Geral, ligado por padrão): quando sai versão nova, o app baixa o instalador da
  Release, confere o SHA-256 publicado nela, que é um executável e que é o MouseModes da versão certa, e instala em
  silêncio fora do jogo. O app fecha, instala e abre de novo na bandeja com as mesmas configurações. Se algo não
  bater, ele não instala e mostra o aviso de antes, para baixar à mão. Vale a partir desta versão: quem está na 1.4.0
  ou antes atualiza à mão uma última vez.
- **Raio-X da partida**: enquanto um jogo da lista estiver aberto no Performance, o app anota a cada 3 s quanto
  processador e quantos dados cada programa em segundo plano usou. Ao fechar o jogo, um aviso mostra quem mais pesou
  (ex.: chrome com média de 18% e pico de 61%, OneDrive com 2,1 GB) e, com um clique, põe o programa na lista para
  fechar ao jogar ou liga o segundo plano calmo. Fica no ícone da bandeja → Raio-X da última partida. Só lê, sem
  administrador; mede quem pesou, não o FPS.
- **Conversor de sensibilidade** (tela inicial → Sensibilidade, ou ícone da bandeja): digite a sensibilidade e o DPI
  do seu jogo e veja o cm/360 (quanto o mouse anda para uma volta completa) e o valor que dá a mesma mira em CS2,
  Apex, TF2, Valorant, Overwatch 2 e Call of Duty. Trocou o DPI? Informe o novo e o app recalcula a sensibilidade de
  cada jogo para a mira não mudar. Para outro jogo, basta informar o yaw dele.
- **Segundo plano calmo** (Ajustes → Turbo, desligado por padrão): em vez de fechar, deixa os outros programas abertos
  com prioridade abaixo do normal e, no Windows 11, no modo de eficiência. Ajuda nas travadinhas quando o processador
  está no limite (navegador, Steam baixando, OneDrive sincronizando). Não mexe no jogo, no programa em primeiro plano
  (no alt-tab ele volta ao normal), nos processos do Windows nem em voz, música, transmissão, overlay, software do
  mouse e anti-cheat (Discord, Spotify, OBS, NVIDIA, G HUB, Razer etc.). Se o app travar com o segundo plano acalmado,
  ele desfaz ao abrir de novo.

## 1.4.0

### Novidades

- **Troca por comando:** `MouseModes.exe --performance`, `--daily` ou `--toggle` troca o modo do app aberto, como o
  atalho. Serve para um botão do Stream Deck, um atalho na área de trabalho ou o Agendador de Tarefas. Se o app não
  estiver aberto, ele abre na bandeja já no modo pedido.
- **Registro do Diagnóstico em inglês:** com o app em inglês, as mensagens do registro também saem em inglês
  (WARN e ERROR no lugar de AVISO e ERRO). O que já estava gravado no `log.txt` continua como foi escrito.

## 1.3.0

### Novidades

- **Teste de mira e DPI** (botão na tela inicial e no ícone da bandeja): alvos por 20 s. O app mede se você passa do
  alvo, se para antes, quantas correções faz e a precisão do clique, e sugere quanto subir ou baixar o DPI no programa
  do seu mouse. As rodadas ficam lado a lado para comparar DPIs.
- **Inglês**: todas as telas seguem o idioma do Windows (português ou inglês), com escolha em ícone da bandeja →
  Idioma / Language. As mensagens do registro do Diagnóstico continuam em português. README em inglês
  (`README.en.md`).

### Correções

- O aviso de monitor desligado mandava ligar em Ajustes → Turbo; a opção fica em Ajustes → Geral.

## 1.2.0

### Novidades

- **Buscar jogos** (Ajustes → Jogos → Buscar): lista os jogos instalados pela Steam e pela Epic, além dos programas
  abertos, para incluir vários de uma vez.
- **Mouse do jogo só com o jogo na tela** (Ajustes → Performance, desligado por padrão): no alt-tab e no desktop, o
  mouse volta à velocidade e à aceleração do Dia a dia.
- **Plano de energia "Anterior"** no Dia a dia: ao sair do Performance, volta ao plano que estava ativo antes (inclusive
  o do fabricante ou um personalizado), e não mais sempre ao Equilibrado. É o padrão em instalações novas.
- **Atalho personalizável** (Ajustes → Geral): qualquer combinação com Ctrl ou Alt. Se outro programa já usar, o app
  tenta as opções de antes e avisa qual ficou.
- **Exportar e importar a configuração** (Ajustes → Geral), para levar jogos, perfis e Turbo para outro PC.
- **Windows para jogos** (no Diagnóstico): mostra o Modo de Jogo, a gravação em segundo plano, o agendamento de GPU e as
  otimizações para jogos em janela, com um botão para a tela certa do Windows. O app não muda nada disso sozinho.
- **Aviso de versão nova**, uma vez por dia e nunca durante o jogo (Ajustes → Geral para desligar, ou ícone da
  bandeja → Procurar versão nova).

### Correções

- O bloqueio da tecla Windows não atrasa mais o teclado durante o jogo.
- Ao abrir, o app não regrava mais o mouse nem o plano de energia. O Dia a dia passa a acompanhar o que você muda no
  próprio Windows.
- A troca de modo não congela mais a janela enquanto o plano de energia é trocado, e um plano de energia que trava não
  segura mais o app.
- Em PCs que escondem planos de energia, o app não cria mais uma cópia nova do Desempenho máximo a cada vez, e o
  Equilibrado é achado direto.
- A configuração não se perde se o PC desligar no meio da gravação.

### Download

- A Release traz o SHA-256 do instalador (no texto e no arquivo `MouseModes-Setup.exe.sha256`), para conferir o
  download.

## 1.1.1

- A Release passa a ter só o instalador, com nome fixo: o botão do README sempre baixa a versão mais recente.

## 1.1.0

- Primeira versão: modos Performance e Dia a dia, troca automática por jogo, perfis por jogo, Turbo (prioridade, tecla
  Windows, Teclas de Aderência, notificações, fechar programas), aviso de taxa do monitor, medidor de polling, teste de
  clique, Diagnóstico e instalador sem administrador.
