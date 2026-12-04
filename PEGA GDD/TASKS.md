# PEGA — Planejamento de produção do vertical slice e da Demo

**Status:** backlog derivado do escopo aprovado e da estratégia vigente em ADR PP-37
**Versão:** 0.8.4
**Atualização:** 2026-12-04
**Escopo:** capacidades de gameplay do vertical slice e evolução posterior da Demo

Este backlog operacionaliza o [MVP.md](MVP.md). O [GDD.md](GDD.md) permanece normativo para regras e comportamento; o MVP define escopo e aceitação; o [ADR-PREPRODUCAO.md](ADR-PREPRODUCAO.md) registra a diretriz arquitetural transversal do PEGA e decisões de produção; este arquivo organiza trabalho executável. Nenhuma tarefa acrescenta ou remove regra de jogo.

## Estratégia de execução vigente — PP-37

Priorizar: **(1)** controles, movimento e capacidades do Player necessárias à perseguição; **(2)** movimento e autonomia dos NPCs com sistemas reais do GDD; **(3)** preparar somente então um ambiente mínimo para observar essas capacidades juntas; **(4)** compor e avaliar a perseguição central; **(5)** depois expandir progressivamente o gameplay; **(6)** amadurecer o conjunto até o vertical slice completo e a Demo. Cada capacidade deve avançar em incrementos coerentes e aproveitáveis. Não fechar microciclos artificiais entre sistemas nem exigir polimento definitivo antes de avaliar a perseguição.

O ambiente de teste conjunto depende da suficiência de Player e NPCs; a composição depende desse ambiente. Isso não exige o Armazém completo nem a Demo para o primeiro teste integrado de perseguição. O escopo final do MVP permanece intacto.

O Immersive Framework é infraestrutura adotada pelo PEGA. Usar contratos/capacidades existentes; não criar tarefas ou checks para repetir validações genéricas de lifecycle, Input Gate, troca de Player ou comportamento interno de componentes. Corrigir falhas concretas de integração PEGA e validar gameplay pertencente ao PEGA.

**Foco vigente (PP-37):** Etapa 5 — expansão progressiva do gameplay após a perseguição central satisfatória, cujo aceite está em [#90](https://trello.com/c/CAKDavbP). Os cards de composição compartilhada #104/#103/#102, autonomia #91, replanejamento #95, arena #87 e perseguição #90 estão concluídos no Trello. O incremento técnico GOAP [#107](https://trello.com/c/4EaOKDHP) está registrado nesta etapa sem alterar a prioridade relativa das demais frentes, reabrir #91/#95 ou incorporar #70.

## 1. Player — controles e movimento para perseguição

- [ ] **VS · Movimento-base e velocidades configuráveis** — movimento do Actor relativo à câmera, projeção no solo, aceleração, rotação, parada, limite diagonal e velocidades especializadas conforme GDD, sem atributo universal de Agilidade. Rastreabilidade: [#34 — movimento e colisão](https://trello.com/c/6pE7J5R0). E03–E04 do cartão permanecem pendentes; a checagem de colisão com o ambiente conjunto ocorre após a preparação do estágio 3.
- [ ] **VS · Responsividade funcional do controle** — evoluir frenagem/desaceleração, resposta a inversões e intensidade analógica proporcional, preservando controles digitais previsíveis, orientação, direção relativa à câmera e limite de velocidade. Rastreabilidade atual: [#85 — responsividade do controle](https://trello.com/c/s7NpZaCd); E03 (calibração analógica) e E04 (aceite manual de gameplay) foram adiados e não são declarados concluídos por este backlog. Inspector final, tuning definitivo, extensão para Petra/P2 e sinais visuais de animação permanecem polimento posterior. Não reimplementar Input Reader/Input Gate do Framework.
- Esquiva, interação contextual, combate e recuperação não são pré-requisitos universais da perseguição. O salto livre foi retirado do design; Atacar terá comando próprio e independente de Interagir (`B`). Antecipá-los para esta prioridade somente se uma necessidade concreta estiver sustentada pelo GDD; caso contrário, evoluem após a avaliação da perseguição central.

## 2. NPCs/larápios — movimento e autonomia para perseguição

- [ ] **VS · Locomoção e comportamento autônomo com GOAP real** — evoluir movimento/velocidade de acordo com a mecânica do Actor e o GDD; usar conhecimento legítimo, percepção, Actions, Desejos e replanejamento na medida necessária para larápios reagirem, fugirem e lidarem com perda/readquisição de alvo sem informação oculta, sequência roteirizada ou FSM substituta. Rastreabilidade dos work packages: [#63 Actions](https://trello.com/c/KAbJVyUl), [#64 Desejos](https://trello.com/c/iWwXiDee), [#68 Knowledge State](https://trello.com/c/WzynxvkM), [#69 percepção](https://trello.com/c/KQmXJWoa), [#95 replanejamento por eventos](https://trello.com/c/EvzWIaW8) e [#91 autonomia para perseguição](https://trello.com/c/UQxoJAWb). #66 e #71 só entram se os casos de contingência/conflito do GDD os exigirem.
- A suficiência do NPC é avaliada no comportamento autônomo pertinente à perseguição, não pela conclusão de roubo, inventário ou combate. O GDD permite fuga sem loot e define o comportamento após perda de um alvo; isso permite desenvolver essa capacidade antes da expansão por itens.
- [ ] **VS · Investigação, POIs e roubo GOAP** — desenvolver busca por oportunidade, investigação ativa, descoberta legítima e roubo com Actions executáveis depois da composição central, sem abandonar o GOAP real nem simplificar as regras do GDD. Rastreabilidade: [#70 — investigação](https://trello.com/c/hFYlIZ5l), extensões do [#63](https://trello.com/c/KAbJVyUl) e aceitação expandida do [#91](https://trello.com/c/UQxoJAWb).
- [ ] **VS-14 · Fuga Final e relógios (Activity Grande Fuga)** — manter GOAP ativo e aplicar contextos/receitas temporais conforme GDD/MVP quando o gameplay expandido e o vertical slice forem compostos. Rastreabilidade: [#73 — temporizadores e resultado](https://trello.com/c/pyQ3yyzf); contextos globais/satisfação de Desejos em [#65](https://trello.com/c/oziocz9k) e [#67](https://trello.com/c/1vUPA1IG).

## 3. Ambiente de teste conjunto

- [ ] **LD-01 · Ambiente mínimo de perseguição** — somente após Player e NPCs satisfazerem seus objetivos atuais, preparar na Mission geometria transitável, obstáculos/colliders e referência de saída suficientes para observar fuga, perseguição, perda/readquisição de contato e interceptação. Não validar layout ideal, conteúdo completo, cofres, prisão, invasão ou apresentação da Demo neste estágio. Rastreabilidade: [#53 — ambiente de teste e evolução do Armazém](https://trello.com/c/t7gPfzuM). E01 permanece com inclusão estática registrada, mas sem aceite manual no Unity; E02–E03 permanecem abertos.

## 4. Composição da perseguição central

- [ ] **VS · Compor e avaliar a perseguição PEGA** — depois da suficiência do Player/NPC e do ambiente mínimo, integrar as capacidades para observar Player perseguir, larápio fugir, antecipação de rota, perda/readquisição de contato e interceptação, conforme GDD. Não exigir item, roubo, combate/confronto ou recuperação como pré-condição desta primeira composição. Rastreabilidade: [#77 — composição da perseguição](https://trello.com/c/YXKa2Hvi).
- [ ] **VS · Critério de saída da perseguição central** — registrar evidência real de gameplay e limitações; prosseguir para expansão quando os comportamentos especificados estiverem satisfatórios. Não definir regras novas nem usar validação genérica do Framework como aceite. O critério deve permanecer ligado aos contratos do GDD, sem inventar limiar numérico de satisfação.

## 5. Expansão progressiva até o vertical slice completo

Depois da perseguição central satisfatória, desenvolver os demais resultados necessários ao MVP em incrementos coerentes, preservando suas fronteiras e a autoridade de posse:

- [ ] **VS · Interação contextual do Player (prova mínima concluída)** — seleção e Pick Up contextual pelo comando Interagir (`B`), sem fallback para ataque. Seleção avançada é posterior. Rastreabilidade: [#37 — interação contextual](https://trello.com/c/wWbleLBj), concluído; [#108 — seleção avançada](https://trello.com/c/OnzrYJ1j).
- [ ] **VS · Itens, posse e transferência** — disponibilidade, portador, posse exclusiva, coleta, soltura, roubo, recuperação e depósito sem duplicação/perda; capacidade configurável por Actor. Rastreabilidade: [#38 — posse e soltura](https://trello.com/c/dCc2lbu7), [#70 — investigação/roubo](https://trello.com/c/hFYlIZ5l) e [#83 — depósito em cofre](https://trello.com/c/687JSVZ0).
- [ ] **VS · Confronto (em evolução)** — **Entregue em c9285c6 (2026-12-04):** comando Atacar independente de Interagir; Tackle direcional com volume BoxCollider consultado durante a janela ativa; resultado por Capacidade × Resistência; recuo configurável; ciclo de knockdown, incapacitação sentada configurável (3 s), recuperação e bloqueio de ações para Player e Dummies. Os Dummies são protótipos, não a integração dos NPCs reais. **Pendente:** integrar o ataque aos NPCs reais quando aplicável e ligar consequências de itens/posse/captura ao fluxo sem acoplá-las ao núcleo do ataque. A dispersão expressiva dos itens continua polimento opcional. Rastreabilidade: [#93 — confronto mínimo](https://trello.com/c/BbLpynTw).
- [ ] **VS · Recuperação e captura** — recuperação temporizada e bloqueio de ações foram entregues para Player e Dummies em c9285c6; permanecem a integração dos NPCs reais, a ativação da assistência entre Actors, o transporte e a captura efetiva por entrega na prisão, incluindo as regras de pausa/retomada previstas no GDD. Rastreabilidade: [#42 — recuperação](https://trello.com/c/BJUgV7EY) e [#39 — captura](https://trello.com/c/Trj9hyl6).
- [ ] **VS · Esquiva e obstáculos especiais** — incluir esquiva/transposições contextuais conforme necessidade do recorte sustentada pelo GDD; não reintroduzir salto livre. Rastreabilidade: [#35 — esquiva](https://trello.com/c/ePIM6alK).
- [ ] **VS · Preparação e invasão** — configurar duração, escolha de cofre, Spawn Seguro e receitas/relógios de invasão segundo GDD/MVP, sem misturar relógios ou declarar pronto/skip fora das regras aprovadas.
- [ ] **VS · GOAP de roubo, proteção e recuperação** — integrar investigação/descoberta de item, ações de roubo, replanejamento por informação válida, posse, confronto e recuperação conforme GDD; se o Player obtiver o item antes, o larápio só altera sua decisão depois de informação legítima. Não substituir o GOAP por roteiro.
- [ ] **VS · Encerramento completo** — compor uma única Mission Route com as Activities **Preparação → Assalto → Disputa pela Relíquia → Grande Fuga → Resultados**. Tratar o encontro/descoberta da Relíquia como marco do Assalto que conduz à Activity Disputa; a Fuga Final do GDD corresponde à Activity Grande Fuga. Cobrir invasão, estados Capturado/Escapou/Não escapou, resolução de itens e Result Activity conforme GDD/MVP; consolidar os dados antes de liberar conteúdo de gameplay. Game Over pertence a outra Route quando exigido pela progressão.
- [ ] **VS · Feedback funcional e sinais mínimos** — o medidor composto da incapacitação sentada e o sinal vermelho dos Dummies foram entregues em c9285c6; permanecem os sinais e timers necessários ao gameplay expandido. Rastreabilidade: [ADR-COMBAT-01](ADRs/ADR-COMBAT-01-feedback-visual-incapacitacao-sentada.md).
- [ ] **VS-16 · Aceitação integrada do vertical slice** — validar manualmente no Unity os cenários solo exigidos pelo MVP após as capacidades correspondentes estarem prontas. Registrar versão, evidência e limitações reais; não repetir testes internos genéricos do Framework.

**Rastreabilidade técnica GOAP (sem reordenar as frentes de gameplay acima):**

- [x] **Núcleo causal mínimo — fundação PEGA** — condições compostas, Goals independentes, Preconditions/Effects, projeção hipotética e busca causal por fatos/Targets conhecidos. O [#106](https://trello.com/c/3uReJ0J3) foi concluído com oito critérios; a compilação no Unity Editor foi reportada manualmente pelo usuário. A entrega mantém o runtime sem integração, conforme seu escopo.
- [ ] **Integração causal à seleção real de planos dos NPCs** — usar o núcleo como autoridade única de formação de planos; preservar a comparação PEGA conjunta de Goals, Desejos e alternativas por peso, custo e características configuradas, sem escolher automaticamente o primeiro resultado; manter conhecimento legítimo, providers, progresso de Actions válidas, satisfação e replanejamento por eventos. Rastreabilidade: [#107](https://trello.com/c/4EaOKDHP). Não cria execução encadeada ainda inexistente, não reabre #91/#95 e não absorve nem bloqueia #70. Autoridades: [GDD — planejamento GOAP](GDD.md#planejamento-inimigo-por-goap), [ADR-GOAP-01](ADRs/ADR-GOAP-01-composicao-e-fronteiras.md), [ADR-GOAP-02](ADRs/ADR-GOAP-02-modelo-causal-e-planejamento.md), [ADR-GOAP-03](ADRs/ADR-GOAP-03-selecao-e-estabilidade.md), [ADR-GOAP-04](ADRs/ADR-GOAP-04-interacoes-informativas.md), [OBJ-08](Analises/pega-objective-specifications.md) e [PP-37](ADR-PREPRODUCAO.md#12-pp-37--primeiro-satisfazer-as-capacidades-da-perseguicao-depois-expandir-o-gameplay).

## 6. Demo — cooperação, conteúdo e refinamento

- [ ] **DEM-01/02 · Dois Players e gameplay cooperativo** — entrada/seleção e controle independente de Rick/Petra, câmera/split-screen e operações compartilhadas conforme MVP; exercitar conflitos sem perda/duplicação de estado. Rastreabilidade: [#28 — entrada e seleção local](https://trello.com/c/oUlBYsNI).
- [ ] **DEM-03 · Gangue da Demo** — aplicar mecânicas e GOAP compartilhados aos quatro arquétipos dos Trapalhões do Crime, variando configurações conforme GDD sem duplicar a lógica.
- [ ] **DEM-04 · Armazém completo e conteúdo** — evoluir o ambiente de teste para Level Design, conteúdo e apresentação da Demo a partir de gameplay real; incluir cofres, prisão, Spawn Points/Spawn Seguro, item principal e rotas da P.G.A. Larópolis conforme MVP. Rastreabilidade: [#53](https://trello.com/c/t7gPfzuM), [#81 — circulação](https://trello.com/c/5Qliadzo) e [#82 — POIs/leitura](https://trello.com/c/r4t1CVUL).
- [ ] **DEM-05 · HUB e fluxo da carreira** — seleção de missão/Briefing, entrada na Mission, resultados/resumo e retorno ao HUB conforme MVP.
- [ ] **DEM-06 · Economia e classificação** — implementar critérios e valores configuráveis do GDD/MVP; não inventar estimativa ou progresso.
- [ ] **DEM-07 · Persistência e repetição** — persistir carreira entre assaltos, sem salvar/retomar assalto em andamento; reinício explícito após bancarrota.
- [ ] **DEM-08 · Apresentação e animações** — clips, Animator/representação, HUD, áudio e feedback final para capacidades funcionais. Rastreabilidade: [#52 — animações de gameplay](https://trello.com/c/zZ0r1BZa).
- [ ] **DEM-09 · Aceitação da Demo** — validar manualmente um e dois Players, carreira, cooperação, gameplay, apresentação, Pause, resultados e persistência, registrando evidência real.

## Fundação e integração PEGA–Framework já aceitas

- [x] **FOUND-01 · Composição PEGA e navegação Mission → Result sem Player.** Aceite e evidências Unity registrados no [relatório FOUND-01](Trabalho/reports/2026-10-10-found-01-unity-validation.md) e no [cartão #79](https://trello.com/c/5BvgU409). Esse resultado cobre somente a fundação/fluxo observado; não comprova movimento, perseguição, gameplay, GOAP ou o encerramento funcional do assalto.
- Capacidades públicas do Framework são consumidas conforme a necessidade concreta da integração PEGA; não existe entregável aberto para revalidar comportamento genérico do pacote.

## Pós-Demo, opcional ou sujeito a playtest

- [ ] Avaliar orçamento de Preparação, investimentos de segurança, novos cenários/gangues, conteúdo narrativo e power-ups conforme GDD/MVP.
- [ ] Avaliar proteção de armários, habilidades por arquétipo, duração de timers, pesos de classificação e balanceamento sem alterar regras-base sem decisão no GDD.

## Referências

- [GDD — contratos completos](GDD.md)
- [MVP — escopo por entrega](MVP.md)
- [ADR de pré-produção — arquitetura transversal e decisões de produção](ADR-PREPRODUCAO.md)
- [Art Book — direção visual](ArtBook.md)

## Histórico de revisão

| Versão | Data | Alteração |
|---|---|---|
| 0.8.4 | 2026-12-04 | Registrado como entrega parcial o ataque Tackle e o ciclo compartilhado de incapacitação/recuperação para Player e Dummies; mantidas explícitas as integrações pendentes de NPCs, assistência acionável, itens e captura. |
| 0.8.2 | 2026-11-17 | Registrado como polimento futuro não bloqueante o efeito mais expressivo de queda e dispersão dos itens no #93. |
| 0.8.0 | 2026-10-25 | Reconciliado o #106 concluído, registrada a integração causal como work package GOAP da Etapa 5 e atualizado o foco vigente conforme os cards concluídos do PP-37, sem reordenar as demais frentes. |
| 0.7.0 | 2026-10-25 | Registrado o núcleo causal mínimo do GOAP como fundação técnica própria, separada de #70; atualizadas as referências dos work packages GOAP para #91/#95. |
| 0.6.0 | 2026-10-16 | Reordenada a produção para satisfazer Player e NPCs, preparar ambiente conjunto, compor a perseguição central e depois expandir gameplay; preservado todo o escopo final do MVP. |
| 0.5.0 | 2026-10-16 | Reordenado o backlog por capacidades do Player, dos larápios, mecânicas compartilhadas, composição do gameplay e evolução da Demo; antecipada a parte funcional da responsividade; separadas fronteiras de Framework, Level Design, captura e depósito; registrada evidência de FOUND-01 concluído. |
| 0.4.1 | 2026-10-10 | Corrigido o critério FOUND-01 para explicitar o Camera Output técnico exigido pelo bootstrap, sem Player Session, assignment de Player ou câmera de gameplay; registrada a evidência Unity disponível. |
