# PEGA — Arquitetura de interação física com objetos

**Data:** 2026-12-04  
**Status:** Aprovado como base de planejamento; proposta técnica, ainda não normativa. A prioridade final entre candidatos será validada antes da implementação.  
**Escopo:** descoberta contextual e execução de operações por Player, com caminho de execução compartilhável por NPCs.

## Intenção

Definir uma arquitetura para o Player identificar alvos físicos válidos e solicitar operações contextuais, preservando a possibilidade de NPCs executarem as mesmas operações por decisão GOAP. Descoberta espacial, decisão, identidade, elegibilidade, execução e apresentação precisam manter autoridades separadas.

## Regras e limites de produção

- O GDD define que Interagir (`B`) considera o alvo à frente, dentro da área válida; o candidato compatível mais próximo tem prioridade e recebe feedback visual. Fase, estado, capacidade, alcance e recursos filtram as operações. Atacar é um comando separado.
- A consulta precisa cobrir um volume tridimensional: alvos abaixo ou acima do eixo corporal e objetos empilhados não podem desaparecer por estarem fora de um raio estreito na altura do personagem. Uma avaliação publica um único foco por vez.
- A câmera não fornece direção de seleção. O Player atual não tem mira/câmera controlável; o movimento PEGA gira a raiz do Actor na direção planar do último input não nulo e conserva a rotação quando o input para. Essa frente do Actor é a referência horizontal disponível, não uma direção vertical de mira.
- Os objetos definem suas ofertas e estados. POIs fixos, itens físicos, Actors e posições válidas sem POI não são uma única categoria de identidade.
- O GOAP de NPCs escolhe ações e alvos a partir de informação autorizada. Conhecimento, tentativa, Effect físico e resultado da execução permanecem distintos conforme ADR-GOAP-04.
- PP-37 prioriza satisfazer a perseguição antes de expandir para interações e itens, salvo uma dependência concreta já definida pelo GDD. Este documento prepara a arquitetura; não antecipa esse gate de implementação.

## Estado do checkout e histórico

O checkout atual (`codex/pega-0.2.0-refrash`, HEAD `f0162f0`) tem ações de Input `Move` e `Attack`, mas não contém fontes de interação, descoberta ou seleção nas pastas de runtime de `Assets/PEGA`. A implementação histórica pode ser inspecionada em `d5de793` na história Git; ela inclui descoberta e seleção volumétricas, reconhecimento de Object Entry e execução de Pick Up compartilhável com NPCs. Ela também tinha uma camada de Perception PEGA em `Assets/PEGA/Perception`, ausente do checkout atual. Os relatórios de 9 e 11 de novembro descrevem essa arquitetura, e o relatório de 9 de novembro registra validação funcional relatada pelo usuário no Unity. Isso ajuda a recuperar decisões e código histórico, mas não comprova compatibilidade ou execução reproduzível no HEAD atual.

O PEGA resolve o Framework pelo caminho local em `Packages/manifest.json` e `packages-lock.json`; o conteúdo instalado declara Framework 1.3.0 e Unity 6000.6.10f1. `IObjectEntryRecognitionQuery.Recognize(Collider)` continua Experimental. Ele reconhece a identidade/ocorrência comprometida do Collider recebido; não descobre candidatos, verifica visibilidade, decide elegibilidade nem autoriza a operação.

## Alternativas consideradas

1. **Raycast único à frente:** descartado como mecanismo completo de descoberta. É adequado para verificar obstrução e pode apoiar uma mira estrita, mas é estreito para reunir candidatos de tamanhos diferentes e selecionar o compatível mais próximo numa área frontal.
2. **BoxCollider trigger permanente no Player:** não recomendado como ponto de partida. Mantém uma lista por eventos de entrada/saída, mas exige sincronizar estado de candidatos e ainda precisa resolver direção, prioridade, compatibilidade e obstrução.
3. **Consulta de volume, seleção PEGA e Raycast de obstrução:** proposta recomendada. Uma consulta de sobreposição num volume frontal 3D reúne candidatos em diferentes alturas; filtros de alcance, elegibilidade e obstrução os validam; a prioridade publica um único candidato. Raycast verifica pontos físicos do candidato e obstruções, sem usar a câmera nem ser a única descoberta. A geometria pode começar como volume orientado em forma de caixa, sem exigir um BoxCollider persistente no Player. A forma e os valores exatos continuam para calibração.

## Desenho proposto

```mermaid
flowchart LR
    P[Input Interagir] --> D[Descoberta espacial PEGA]
    D --> R[Reconhecimento físico quando houver identidade]
    R --> S[Elegibilidade e foco do Player]
    S --> Q[Solicitação da operação]
    G[GOAP + Knowledge autorizado] --> Q
    Q --> V[Revalidar Actor, alvo, fase, alcance e recursos]
    V --> X[Executar operação do alvo]
    X --> W[World State / Knowledge autorizado / resultado]
    S --> F[Feedback de foco e opções]
    X --> F
```

### Descoberta, identidade e foco

- A descoberta espacial pertence ao PEGA. A consulta de volume produz evidência física momentânea; não altera conhecimento nem concede permissão.
- Para um Collider declarado como Object Entry, usar a consulta de reconhecimento do Framework resolvido para mapear vários colliders à mesma raiz lógica. Respeitar os resultados `Unrecognized`, `Invalid`, `Unavailable` e `Ambiguous`; não inferir identidade por nome, `Transform.root` ou Rigidbody. Se Actors forem candidatos a uma operação contextual, reconhecê-los pelo contrato de ocorrência de Actor, sem convertê-los em Object Entries.
- O foco do Player filtra candidatos pela geometria frontal, alcance, estado/operação possível e obstrução; entre candidatos válidos, aplica a prioridade mais próxima definida pelo GDD. A câmera não determina o alvo.
- O foco é singular mesmo quando o volume contém uma pilha. A proposta inicial é filtrar primeiro elegibilidade e alcance físico; ordenar pelo menor afastamento tridimensional entre o ponto de interação do Actor e a superfície alcançável do collider; usar alinhamento horizontal com `Actor.transform.forward` como critério secundário e identidade estável como desempate. Reter o foco atual somente para evitar alternância entre scores praticamente iguais. Nunca usar ordem de retorno de Physics como desempate.
- A seleção histórica usava pesos combinados de distância, volume e direção. Esses valores não são normativos e a combinação ponderada pode contrariar a prioridade do GDD pelo mais próximo; reaproveitar a evidência e o fluxo, mas validar uma ordenação nearest-first antes de portar essa parte.
- Se dois alvos empilhados permanecerem igualmente alcançáveis, o algoritmo ainda deve escolher apenas um e informar esse foco visualmente. Operar o alvo pode revelar o próximo da pilha. Ciclagem manual entre alvos sobrepostos não está definida pelo GDD; só deve ser proposta como entrada adicional se uma prova de seleção mostrar que posição e direção do Actor não permitem alcançar o alvo desejado.
- Um item ou POI pode ser uma ocorrência identificada. Uma posição válida sem POI deve continuar sendo tratada como affordance espacial de colocação, sem fabricar Object Entry ou Actor. Identidade de Actor continua distinta de identidade de Object Entry.
- O foco serve à apresentação e ao comando do Player. NPCs não leem esse foco: suas Actions e Targets vêm do GOAP e do Knowledge autorizado.

### Execução compartilhada

- O Player fornece a intenção contextual e solicita a operação oferecida pelo alvo selecionado. Se houver várias opções, o menu rápido do GDD apresenta somente as opções válidas e não pausa o relógio, a IA ou o outro Player.
- O NPC solicita a operação que o GOAP selecionou para um alvo conhecido. Ele não consulta o seletor do Player nem recebe fatos de descoberta que não pertençam à sua política de percepção/conhecimento.
- Um caminho de execução do PEGA revalida, no instante da operação, estado do Actor, identidade/estado do alvo, fase, alcance, capacidade, recursos e disponibilidade. A validação deve proteger transferências simultâneas para que itens, slots e recursos não sejam duplicados.
- A execução reporta resultado separadamente de Effects físicos e informação aprendida. Uma recusa só revela informação permitida pela regra da mecânica; não confirma sucesso nem aplica Effects de sucesso.
- Cada alvo compõe apenas as ofertas pertinentes. Evitar um manager global de interações, um Actor universal para todos os objetos ou uma hierarquia genérica sem necessidade demonstrada.

## Calibração e observabilidade

Quando implementados, parâmetros de alcance, ângulo/volume e tolerância física que precisem de balanceamento devem estar serializados no Inspector com nomes legíveis, unidades, tooltips e faixas válidas. Gizmos de desenvolvimento devem mostrar a mesma geometria e os mesmos candidatos/resultados usados pela simulação; não devem influenciar seleção nem revelar conhecimento ao GOAP. A configuração geométrica deve aparecer em Edit Mode e Play Mode; estado dinâmico só quando existir. Usar o logger canônico para transições e recusas relevantes, nunca por frame.

Os valores registrados no relatório e no código histórico de novembro — inclusive alcance, ângulos, pesos e margens de foco — eram configuração de demonstração. Não são valores normativos nem devem ser copiados como balanceamento aprovado.

## Critérios para uma implementação futura

1. Com vários candidatos válidos, o foco respeita alvo à frente, alcance, prioridade por proximidade e obstrução; trocar ou perder foco atualiza feedback corretamente.
2. Colliders múltiplos de uma mesma ocorrência não criam alvos lógicos duplicados; reconhecimento inválido/ambíguo não vira autorização.
3. Mudanças entre foco e execução — alvo ocupado, removido, fora de alcance, Actor incapacitado ou fase alterada — impedem Effects indevidos e retornam resultado explícito.
4. `B` nunca vira fallback de ataque; o comando de ataque permanece independente do foco.
5. Player e NPC podem pedir a mesma operação e respeitam o mesmo estado do alvo e inventário; a decisão e o conhecimento do NPC continuam no GOAP.
6. Em concorrência cooperativa, nenhuma operação duplica itens, ocupação ou recursos. A política detalhada de prioridade entre Players continua sujeita ao protótipo definido no GDD.
7. A inspeção estática confirma composição e referências; validação de importação, Editor e Play Mode é registrada separadamente quando o incremento for implementado.

## Fora deste desenho e pontos ainda abertos

- Não implementa código, altera GDD/MVP/ADR/TASKS/Trello, muda o Framework ou define APIs públicas novas.
- Não fixa a forma final do volume, cadência de consulta, valores de alcance/ângulo, hierarquia de menu ou apresentação final; devem ser calibrados contra a geometria e o controle atuais do Player.
- Não define a representação técnica de affordances de colocação sem POI, nem a política detalhada de concorrência de dois Players.
- Antes de qualquer implementação, reconciliar por que o código descrito nos relatórios de novembro não está no checkout atual e decidir se será recuperado ou refeito. Validar as integrações contra o conteúdo e o README/CHANGELOG da versão efetivamente resolvida; a diferença do MVP, que ainda cita 1.2.0-preview.4, não é por si só bloqueio nem autorização para atualizar dependência.

## Rastreabilidade

- [GDD](../../../PEGA%20GDD/GDD.md): Controles/Interação; Inventário, transferência e soltura; Capacidades de interação; POIs fixos; Tipos de interação.
- [MVP](../../../PEGA%20GDD/MVP.md): primeiro vertical slice e Demo.
- [ADR de pré-produção](../../../PEGA%20GDD/ADR-PREPRODUCAO.md): PP-37, diretriz arquitetural transversal e alinhamento dos controles do Player.
- [ADR-GOAP-04](../../../PEGA%20GDD/ADRs/ADR-GOAP-04-interacoes-informativas.md): tentativa, recusa informativa, Effects e conhecimento.
- [Emenda PEGA sobre reconhecimento físico](../../../PEGA%20GDD/ADRs/IF-ADR-014-AMENDMENT-001-PHYSICAL-OBJECT-ENTRY-RECOGNITION.md): proposta de fronteiras e decisões pendentes, não contrato de API aceito.
- [Relatório histórico de descoberta e seleção](../../../PEGA%20GDD/Trabalho/reports/2026-11-09-player-object-entry-discovery-selection-feedback.md) e [relatório histórico de interação Player/NPC](../../../PEGA%20GDD/Trabalho/reports/2026-11-11-actor-interaction-and-pick-up-integration.md).
- [API pública do Framework resolvido](../../../../ImmersivePackages/com.immersive.framework/Documentation~/API/Public-API.md) e [guia de reconhecimento de Object Entry](../../../../ImmersivePackages/com.immersive.framework/Documentation~/Guides/Object-Entry-Occurrence-Queries.md).
- [Mecânica de movimento do Actor](../../../Assets/PEGA/Movement/Actor/PegaActorMovementMechanic.cs), que orienta a raiz pelo último input planar e conserva a rotação sem input, e [mecânica de ataque](../../../Assets/PEGA/Attacks/Runtime/PegaActorAttackMechanic.cs), que já usa consulta de volume, raycasts e Gizmos como referência técnica PEGA.
- Histórico Git `d5de793` (`fix(pega): use player-centered 3d object selection`): código anterior da seleção e descoberta volumétricas, ausente do HEAD atual.
