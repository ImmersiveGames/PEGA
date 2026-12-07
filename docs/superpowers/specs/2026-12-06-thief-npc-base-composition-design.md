# Composição-base de um Larápio — Design

> Status: composição-base e limpeza aprovadas concluídas; importação/compilação pelo Unity CLI concluídas; observação manual em Play Mode pendente.
> Data: 2026-12-06

## Intenção

Criar uma composição de produção para um Larápio do PEGA, separada dos Dummies de combate, usando as mecânicas compartilhadas do Actor, um modelo visual real e um controlador de animação próprio. Reaproveitar os clips do Player porque os modelos usam o mesmo esqueleto. Colocar um exemplar na Activity de Assalto para conferir essa composição junto do Player.

Este corte estabelece a composição física e visual do Larápio e as capacidades necessárias para as ações do Player. Não há driver autônomo de movimento nem de ataque; a lógica real de NPC fica para um incremento futuro.

## Decisões já confirmadas

- Criar um prefab-base separado. Manter os prefabs DUMMY como fixtures de teste.
- Colocar um exemplar do novo prefab em Activity_AssaultContent.unity, em um grupo de cena distinto de CombatTestDummies_TEMP.
- Não incluir comportamento autônomo de movimento ou ataque no prefab-base do Larápio.
- Não implementar GOAP neste incremento.
- Deixar Perception e conhecimento para incrementos próprios, mesmo sendo capacidades separáveis do planejador.
- Incluir um modelo visual de Larápio. O modelo específico ainda é uma chamada desta proposta.

## Evidências do estado atual

- DUMMY_Target_PlayerTackle_TEMP.prefab já combina declaração e publicação NonPlayer, estado de participação e combate, movimento compartilhado com fonte neutra, feedback de incapacitação e as ações de custódia/transporte do Player.
- DUMMY_Attacker_OnContact_TEMP.prefab já combina declaração/publicação NonPlayer, consulta de ocorrência, estado de participação/combate, mecânica física de ataque, volume de ataque e acionamento por contato.
- Os papéis estão divididos: o alvo não contém `ActorOccurrenceQueryBinding`, mecânica/volume de ataque ou inventário físico; o atacante contém a consulta e o ataque, mas não as ações de custódia/transporte. `PegaActorPhysicalInventory` já existe no runtime host do Player com capacity 5 e parâmetros de queda física definidos.
- Os dois Dummies usam visuais primitivos e separam alvo e atacante em Actors diferentes.
- No levantamento inicial, ainda não havia pasta ou prefab de produção em Assets/PEGA/NPC; a composição foi criada neste incremento.
- Os FBX dos Larápios estão disponíveis. O FBX do Ladrão Listrado está configurado como Humanoid, gera Avatar a partir do modelo e não importa clips próprios (`importAnimation: 0`). O Animator Controller atual do Player já usa os clips `idle`, `Running`, `Tackle`, `Fall Flat`, `SitDazed_Loop` e `GetUPFromSit`.
- `PegaActorAnimationPresenter` já traduz gameplay para o Animator usando `Run` (Bool) e os triggers `Tackle`, `Knockdown` e `GetUp`. Não há Animator Controller específico para Larápios.
- A declaração de Actor NonPlayer e ActorOccurrencePublication pertencem ao root físico do Actor. O root continua dono de identidade, pose e colisão.

## Objetivos

- Ter um Actor NonPlayer que o Player possa atacar, incapacitar, capturar, carregar e levar à prisão, mantendo inventário físico.
- Substituir o corpo primitivo por um modelo de Larápio sob o root físico.
- Apresentar queda, incapacitação, custódia e recuperação com o Animator próprio do Larápio; movimento e ataque autônomos aguardam a lógica real de NPC.
- Preservar a identidade e publicação de ocorrência do Framework e reutilizar as mecânicas PEGA existentes.
- Separar a composição reutilizável do Actor das fontes provisórias de intenção usadas para provar o comportamento atual.
- Comunicar visualmente incapacitação e custódia usando a apresentação que já existe ou a menor adaptação necessária.

## Fora do escopo

- Planner, GOAP, Goals, Desejos, Action Definitions, seleção de Targets e replanejamento.
- Percepção NPC, estado de Knowledge, compartilhamento de informação e membership de Gangue.
- Navegação autônoma, NavMeshAgent ou nova política de perseguição/fuga.
- Spawn Points, receitas de invasão ou produção dinâmica de vários Larápios.
- Novas capacidades especiais ou balanceamento de arquétipos.
- Criar clips novos para os Larápios ou alterar o Animator Controller e os assets do Player.
- Alterações no GDD, MVP, ADRs ou pacotes Immersive.

## Abordagens consideradas

### A — Prefab-base de produção separado — escolhido

Criar um root de Actor de Larápio com as capacidades PEGA/Framework compartilhadas, mantendo os Dummies apenas como fixtures de teste; nenhuma fonte de intenção provisória dos Dummies será reutilizada no Larápio. Adicionar um exemplar do prefab na Activity de Assalto.

Isso permite compor em um Actor as capacidades necessárias para as ações do Player e manter a mecânica de ataque disponível sem importar os drivers de prova dos Dummies.

### B — Promover um Dummy existente

Renomear e expandir o prefab de alvo ou atacante até ele se tornar o Larápio de produção.

Não escolhido porque mistura o fixture de combate com o Actor de produção, mantém responsabilidades partidas entre os dois Dummies e dificulta comparar regressões com a prova atual.

## Desenho escolhido

### Root físico e identidade

O root do prefab contém a declaração NonPlayer do Framework, ActorOccurrencePublication, o CharacterController e os componentes PEGA que precisam da identidade física do Actor. ActorOccurrenceQueryBinding fica disponível no mesmo root para a validação de ocorrência usada pela execução do ataque.

A instância da Activity recebe um ActorId próprio e uma identidade de Object Entry válida para o alvo interativo. Identidade e ocorrência não são derivadas do nome do GameObject. O prefab-base não será duplicado como uma receita de spawn neste incremento.

### Mecânicas PEGA compartilhadas

Compor no root:

- PegaActorParticipationState e PegaActorCombatState.
- Não incluir PegaActorMovementMechanic no prefab-base: nenhuma fonte de intenção de movimento de Dummy compõe o Larápio.
- PegaActorAttackMechanic e um único PegaActorAttackVolume, preservando as dimensões e os tempos do Dummy.
- PegaActorPhysicalInventory com a configuração já usada pelo runtime host do Player (capacity 5 e os mesmos parâmetros de exibição/queda), sem alterar o default global nem tratar esse valor como balanceamento final da gangue.
- PEGAActorObjectInteractionMechanic configurado com participante `Npc`, para que o Actor possa solicitar futuramente as mesmas operações de Object Entry.
- ObjectEntryDeclaration, agregador e ofertas de custódia/transporte usadas pelo Player. A disponibilidade continua condicionada ao estado de combate do NPC e ao estado do transporte.

O prefab-base não recebe adaptadores de movimento ou ataque de CombatDummies. PegaActorAttackMechanic permanece como capacidade sem fonte autônoma de intenção. Os drivers de prova continuam restritos aos DUMMYs.

### Visual e animação

Usar o FBX do Ladrão Listrado: o GDD o descreve como o ladrão comum e legível da gangue inicial. O modelo fica como filho visual do root, abaixo do pivot físico. Manter a escala nativa do FBX em (1, 1, 1) e ajustar a altura e o centro do CharacterController aos bounds nativos do modelo; colliders e volumes de gameplay pertencem ao root/filhos técnicos e não dependem dos ossos do modelo. O Avatar Humanoid gerado pelo FBX recebe um Animator com o controller dedicado ao Larápio. Root motion permanece desligado para o CharacterController continuar dono do deslocamento.

Criar um Animator Controller próprio para o Larápio, sem substituir nem editar o controller do Player. Reaproveitar os clips existentes do Player: `idle`, `Running`, `Tackle`, `Fall Flat`, `SitDazed_Loop` e `GetUPFromSit`. O controller apresenta Idle/Running via `Run`, Tackle via trigger `Tackle`, queda via trigger `Knockdown` e loop sentado após a queda; o trigger `GetUp` leva do loop sentado à animação `GetUPFromSit`, que retorna ao Idle. O trigger de recuperação é produzido quando o estado de gameplay entra em Recovery. Incapacitação e custódia mantêm a pose/loop sentado até uma recuperação permitida pelo gameplay.

Adicionar `PegaActorAnimationPresenter` no ramo visual do Actor. O controller deve expor os parâmetros exatos que o Presenter já lê: `Run` (Bool), `Tackle` (Trigger), `Knockdown` (Trigger) e `GetUp` (Trigger). Importação do FBX e avaliação do Avatar/clips devem ser confirmadas pelo Unity CLI; não criar ou alterar clips do Player para contornar incompatibilidades sem registrar a necessidade no resultado.

Usar `PEGA_SeatedIncapacitationBarPart` com `PegaActorSeatedIncapacitationBarPresenter` para exibir o tempo restante da incapacitação. Preservar a indicação visual de incapacitado, sob custódia e capturado que já existe nos Dummies; se a apresentação atual estiver presa ao namespace Prototypes, movê-la para a camada de apresentação do Actor sem mudar seu comportamento.

### Activity de prova

Adicionar uma instância do prefab em Activity_AssaultContent.unity, sob um novo grupo de cena LarapioProductionProof. Manter CombatTestDummies_TEMP, os seus fixtures e as alterações pessoais preexistentes.

O exemplar deve ficar em posição visível e sem sobrepor Player, objetos de prova ou volumes de ataque no início da Activity. O ActorId e o ObjectEntryId da instância devem ser explícitos e únicos dentro da composição atual.

## Critérios de aceite

- O novo prefab reúne as capacidades necessárias para as ações do Player sem herdar os drivers de prova dos Dummies; os fixtures permanecem intactos.
- O root tem identidade NonPlayer e publicação Framework válidas; os componentes de gameplay apontam para o mesmo Actor físico.
- O modelo de Larápio é visível como filho do root; não há corpo primitivo de Dummy no prefab de produção.
- O ramo visual usa Avatar Humanoid do Ladrão Listrado, `PegaActorAnimationPresenter` e um Animator Controller próprio com os quatro parâmetros requeridos; o controller e os clips do Player permanecem sem alterações.
- O controller mantém os estados Idle/Run, Tackle, queda, loop sentado e recuperação com root motion desligado; sem fonte autônoma de NPC, Run e Tackle não são acionados neste corte.
- O Player consegue incapacitar o Larápio, ver a barra de recuperação, colocá-lo em custódia, carregá-lo e concluir a captura na prisão usando as mecânicas atuais.
- A animação do Larápio apresenta visualmente queda, incapacitação e recuperação; mudança de cor é reservada aos DUMMYs e não compõe o prefab do Larápio.
- O Larápio não se desloca nem inicia ataques autonomamente neste corte; as mecânicas necessárias para o Player atacá-lo, incapacitar, capturar e transportar permanecem disponíveis.
- A composição inclui inventário físico, sem mudar os defaults globais nem acrescentar um segundo inventário.
- A instância nova fica separada do grupo de fixtures DUMMY; os assets e conteúdo pessoal já existentes permanecem intactos.
- Nenhum código ou asset de GOAP, Perception ou Knowledge é adicionado.
- A validação estática e a importação/compilação via Unity CLI são registradas separadamente de qualquer observação manual em Play Mode. Não declarar autonomia ou aceitação de comportamento GOAP neste corte.

## Decisões de implementação deixadas ao construtor

- Manter a capacidade de inventário no default já serializado, sem balancear a gangue.
- Reusar as mecânicas PEGA existentes; não criar Action/Input assets por interação.
- Reutilizar os clips e o Presenter existentes do Player em um Animator Controller dedicado ao Larápio; não alterar o controller nem os clips do Player.
- Reutilizar o modelo já presente e a barra de incapacitação existente antes de criar nova apresentação.
- O Larápio não possui presenter de mudança de cor; sua animação comunica os estados. PegaCombatDummyIncapacitationFeedback mantém sua implementação original e permanece restrito aos DUMMYs.
- Preservar os DUMMYs e os scripts ainda usados por seus fixtures; não acoplar esses adaptadores ao prefab-base do Larápio.


## Revisão aprovada após o port — 2026-12-06

- O prefab-base do Larápio não contém ContactAttackTrigger, PegaCombatDummyContactAttack, PegaCombatDummyMovementIntentSource, PegaActorMovementMechanic ou presenter de cor.
- PegaActorAttackMechanic continua composto como capacidade, sem driver autônomo que solicite ataques. O Animator continua preparado; Run e Tackle não recebem intenção de NPC neste corte.
- A mudança de cor não compõe o Larápio; a animação é o feedback visual de seus estados. Os DUMMYs conservam PegaCombatDummyIncapacitationFeedback e suas cores.
- PegaCombatDummyKnockbackFeedback foi removido após a busca confirmar que não havia referências em código ou assets. Os prefabs DUMMY e seus scripts usados permanecem preservados.