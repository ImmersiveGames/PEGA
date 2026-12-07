# Plano: composição-base do NPC Larápio

## Objetivo

Montar um Actor NonPlayer de produção chamado Larápio, separado dos Dummies, com o modelo Ladrão Listrado, Animator Controller próprio com clips do Player e as capacidades necessárias para as ações do Player. O prefab-base não terá movimento nem ataque autônomos até existir lógica real de NPC; GOAP, Perception e Knowledge continuam adiados.

## Arquivos e assets

### Criar

- `Assets/PEGA/NPC/Larapios/Animation/PEGA_Larapio_Animator.controller`
- `Assets/PEGA/NPC/Larapios/Prefabs/PEGA_Larapio_Visual.prefab`
- `Assets/PEGA/NPC/Larapios/Prefabs/PEGA_Larapio_Base.prefab`

### Alterar

- `Assets/PEGA/GameFlow/Mission/Scenes/Activities/Activity_AssaultContent.unity` — incluir uma instância sob `LarapioProductionProof`, fora do grupo `CombatTestDummies_TEMP`.

### Reusar sem alterar

- `Assets/PEGA/Arts/3D Models/Characters/Larapios/Striped Robber/FBX/Striped Robber.fbx`
- Clips em `Assets/PEGA/Arts/3D Models/Characters/Player/Rick Ronda/Animations`: `idle.anim`, `Running.anim`, `Ataques/Tackle.anim` e `Quedas/Fall Flat.anim`.
- `Assets/PEGA/Arts/3D Models/Characters/SitDazed_Loop.anim` e `GetUPFromSit.anim`.
- `Assets/PEGA/Presentation/Actor/PegaActorAnimationPresenter.cs` e `PegaActorSeatedIncapacitationBarPresenter.cs`.
- `Assets/PEGA/Player/PEGA_PlayerActorRuntimeHost.prefab` como origem da configuração física já usada pelo `PegaActorPhysicalInventory` (capacity 5 e parâmetros de queda).
- Os DUMMYs atuais como referência de composição e fixture; não renomear, mover nem alterar os prefabs de prova.

## Etapas

### 1. Conferir a composição e o estado de trabalho

- Verificar no projeto real a composição atual de `DUMMY_Target_PlayerTackle_TEMP.prefab` e `DUMMY_Attacker_OnContact_TEMP.prefab`, incluindo referências serializadas, volumes, valores de combate e feedback.
- Considerar que o Dummy alvo não inclui AttackMechanic, ActorOccurrenceQueryBinding ou inventário; acrescentar ao novo Actor o conjunto de ataque/consulta do Dummy atacante e o inventário configurado como o Player.
- Inspecionar a instância e a hierarquia atual da Activity de Assalto antes de editar; preservar alterações existentes do responsável pelo projeto.
- Confirmar a configuração Humanoid/Avatar do FBX e que os clips compartilhados são utilizáveis pelo Avatar do Larápio no import do Unity.
- Obter um estado Git legível antes de modificar conteúdo; se o Git não permitir identificar as alterações preexistentes, parar antes de gravar prefabs ou cena e relatar o bloqueio específico.

### 2. Criar o Animator Controller dedicado

- Criar `PEGA_Larapio_Animator.controller` com `Run` (Bool), `Tackle` (Trigger), `Knockdown` (Trigger) e `GetUp` (Trigger), que são os parâmetros consumidos pelo Presenter existente.
- Configurar Idle como estado inicial; `Run` conduz entre `idle` e `Running`.
- `Tackle` conduz ao clip de ataque e retorna ao Idle após o fim do clip.
- `Knockdown` conduz a `Fall Flat`; ao terminar a queda, o controller passa a `SitDazed_Loop` e permanece nele durante incapacitação/custódia.
- `GetUp`, recebido quando o gameplay entra em Recovery, conduz a `GetUPFromSit`, que retorna ao Idle ao terminar.
- Desligar root motion no Animator. Não modificar o controller, os parâmetros ou os clips do Player; Run e Tackle ficam preparados, sem driver de intenção NPC neste corte.

### 3. Montar o visual reutilizável

- Criar `PEGA_Larapio_Visual.prefab` com o FBX do Ladrão Listrado, Avatar Humanoid gerado pelo FBX, `Animator` usando o controller novo e root motion desligado.
- Adicionar PegaActorAnimationPresenter ao ramo visual, garantindo que encontre o Animator e as capacidades de combate/ataque no Actor pai. Sem PegaActorMovementMechanic, Run permanece inativo.
- Ajustar apenas o transform do ramo visual para que o modelo se alinhe ao root físico; manter colliders e volumes de gameplay fora do rig visual.

### 4. Montar o prefab-base de produção

- Criar o root do prefab-base com identidade NonPlayer, publicação/consulta de ocorrência do Framework, CharacterController e capacidades de participação, combate, ataque, inventário e interação. Não compor mecanismo ou fonte de movimento autônomo.
- Compor as capacidades de combate necessárias para as ações do Player e manter PegaActorAttackMechanic sem driver de intenção. Acrescentar um único PegaActorPhysicalInventory com os valores atuais do Player (capacity 5, offset 1.15 m, espaçamento 0.25 m e forças de queda 4/2.5 m/s, giro 720 graus/s), sem alterar defaults globais nem fixar balanceamento final.
- Não usar adaptadores de CombatDummies no prefab-base: remover a fonte de movimento neutra, o movimento compartilhado sem intenção e o gatilho/ataque por contato. Manter PegaActorAttackMechanic apenas como capacidade sem fonte autônoma.
- Compor custódia/transporte, a barra de incapacitação e o feedback de animação já existente; não adicionar presenter de mudança de cor ao Larápio.
- Configurar `PEGAActorObjectInteractionMechanic` como participante `Npc`, manter o modelo visual na escala nativa (1, 1, 1) e ajustar altura/centro do CharacterController aos bounds nativos do modelo.
- Garantir um ActorId e ObjectEntryId explícitos e únicos para a instância de cena.

### 5. Inserir a prova na Activity de Assalto

- Por Unity CLI licenciado, adicionar uma instância do prefab-base sob o novo grupo `LarapioProductionProof`.
- Posicionar e orientar o Larápio sem sobrepor Player, fixtures DUMMY, volumes de ataque ou objetos de interação.
- Não recriar nem reformatar a cena inteira: fazer apenas a alteração estrutural necessária para preservar autoria existente.

### 6. Verificar e registrar

- Fazer inspeção estática de GUIDs/referências, identidade única, composição de componentes, parâmetros e transições do Animator, root motion desligado e isolamento da instância em relação aos Dummies.
- Importar e compilar pelo Unity CLI, conferindo os logs de erro e de importação do Humanoid/clips.
- Registrar separadamente o que foi verificado por CLI e o que ainda depende de observação visual em Play Mode; não declarar o teste manual como realizado sem observá-lo.
- Não adicionar nem executar uma suíte automatizada neste incremento.

## Composição atualizada após o port e validação via Unity CLI

- A escala do ramo visual foi restaurada para (1, 1, 1), preservando a altura nativa de 2.75 m do FBX. O CharacterController foi alinhado a 2.75 m de altura e centro Y 1.375 m.
- O Unity CLI no projeto real salvou a limpeza do prefab e removeu o script órfão; a importação/compilação final terminou com exit code 0. A execução foi observada no log do CLI, sem Play Mode.

## Limites

- Não criar GOAP, Goals, Actions, Perception, Knowledge, NavMeshAgent, spawn/recipe system ou comportamento autônomo novo.
- Não editar os assets do Player, os DUMMYs, os defaults globais de inventário, o GDD ou os pacotes Immersive.
- Todo authoring, import e compilação Unity deve ocorrer pelo CLI no projeto real `D:\Projetos\PEGA`.
- Preservar o estado pré-existente da cena e dos demais assets. Não fazer commit se o estado do repositório não puder ser identificado com segurança.

## Critérios de conclusão

- Os prefabs visual e base existem, referenciam o modelo correto e o controller independente, e o Animator satisfaz os parâmetros esperados pelo Presenter.
- O controller cobre Idle/Run, Tackle, queda, loop sentado e recuperação; Player controller e clips permanecem intactos.
- O prefab-base unifica os papéis exercitados pelos Dummies, e a instância da Activity permanece no grupo de prova separado.
- Unity CLI termina importação e compilação sem erros relacionados aos assets adicionados/alterados.
- Os resultados da verificação estática, da compilação e das limitações de Play Mode ficam registrados para a revisão.

## Registro da execução

- Unity CLI no projeto real D:\Projetos\PEGA executou o authoring e a importação/compilação final. A limpeza aprovada foi salva pelo método de Editor em batchmode; a compilação final reportou compile time e encerrou com exit code 0.
- O controller dedicado, o prefab visual do Ladrão Listrado e o prefab-base permanecem; o prefab-base mantém capacidades para as ações do Player, inventário físico e interação, sem movimento ou ataque autônomos.
- O Animator usa Avatar Humanoid válido; o ramo visual mantém escala nativa `(1, 1, 1)`; o CharacterController corresponde à altura nativa de 2.75 m e ao centro em Y de 1.375 m. Root motion está desligado. Os estados usam os seis clips listados no plano; nenhum clip ou controller do Player foi alterado.
- A Activity recebeu um único `PEGA_Larapio_StripedRobber_PROOF` sob `AssaultOnlyContent/LarapioProductionProof`, nas coordenadas locais `(5, 0, 5)`. A validação confirmou o grupo de Dummies com quatro filhos e `PEGA_PrisonRegion_TEMP` preservados.
- As hashes de `packages-lock.json`, dos dois prefabs DUMMY, do Animator Controller do Player e do `.meta` do FBX do Larápio permaneceram iguais às hashes de pré-authoring. A cena e o `packages-lock.json` continuam modificados no inventário Git; o arquivo temporário de teste existente ficou intacto.
- O script temporário `Assets/Editor/PEGA/LarapioCliAuthoring.cs` e suas pastas/metadados foram removidos depois do authoring. Não foram criados scripts runtime nem assets Action/Input.
- Não foi adicionada nem executada uma suíte automatizada, e nenhum Play Mode foi observado nesta sessão.
- `git status` continua falhando com `fatal: this operation must be run in a work tree`; git ls-files --others listou os assets e documentos untracked; os arquivos-fonte e prefabs DUMMY relevantes foram comparados com HEAD e seus hashes coincidiram. Nenhum commit foi feito neste incremento.

## Resultado da limpeza aprovada

- Removidos do prefab-base ContactAttackTrigger (collider, rigidbody e ataque de contato), PegaCombatDummyMovementIntentSource e PegaActorMovementMechanic.
- Removido do prefab-base o presenter de cor; a animação do Larápio permanece como feedback visual de estado.
- PegaCombatDummyIncapacitationFeedback foi restaurado à implementação original e continua apenas nos DUMMYs; seus prefabs e referências não foram alterados.
- PegaCombatDummyKnockbackFeedback e seu .meta foram excluídos por estarem sem referências.
- A Activity de Assalto não foi alterada nesta limpeza. O CLI confirmou a importação/compilação; Play Mode não foi observado.