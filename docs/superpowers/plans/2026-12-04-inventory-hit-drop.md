# Feature Implementation Plan: Inventário cai ao receber impacto

**Required subskill:** superpowers:executing-plans
**Status:** Aprovado; implementação no branch codex/pega-inventory-drop. Compilação Unity CLI passou; Play Mode manual pendente.
**Goal:** Reduzir a coleta para 0,25 segundo e lançar fisicamente todos os itens já carregados quando o Actor recebe um impacto válido.
**Architecture:** PegaActorCombatState publica um evento síncrono apenas para impactos aceitos; PegaActorPhysicalInventory assina no mesmo Actor e solta cada PegaObjectEntryPhysicalItem; o item restaura o estado físico e recebe velocidades lineares e angulares calibráveis.
**Tech stack:** Unity 6000.6.10f1, C#, Rigidbody, Unity Editor CLI, PEGA PegaLogging.
**Approved spec:** docs/superpowers/specs/2026-12-04-inventory-hit-drop-design.md
**Global constraints:** Trabalhar somente em D:\Projetos\PEGA, branch codex/pega-inventory-drop; não alterar GDD/MVP/ADR, Immersive Framework, capacidade padrão do inventário ou composição de NPCs; usar Unity CLI para authoring e compilação; não usar async, Task ou corrotinas; preservar o arquivo de cena pessoal não rastreado; não adicionar ou executar testes automatizados nesta tarefa.
**Review focus:** Garantir que impactos ignorados não soltem itens; todos os itens comprometidos saiam do inventário uma única vez por impacto; Rigidbody e colliders voltem ao estado físico correto; direções de lançamento separem itens simultâneos; os dois itens de demonstração tenham duração de 0,25 s e Rigidbody. A verificação será estática, por importação/compilação via Unity CLI e por uma lista curta de validação manual em Play Mode.

## Task 1: Publicar impactos válidos e soltar o inventário

**Files**
- Modify Assets/PEGA/Actors/Runtime/PegaActorCombatState.cs
- Modify Assets/PEGA/Interactions/Runtime/PEGAActorPhysicalInventory.cs
- Modify Assets/PEGA/Interactions/Runtime/ObjectEntry/PEGAObjectEntryPhysicalItem.cs

**Steps**
1. Adicionar em PegaActorCombatState um evento tipado com estado e resultado do combate. Emiti-lo sincronicamente somente para KnockbackOnly e Incapacitated, depois da classificação e dos efeitos de incapacitação existentes.
2. Fazer o inventário localizar o estado de combate no mesmo Actor, assinar em OnEnable e remover a assinatura em OnDisable. No evento, percorrer uma cópia ou iterar removendo com segurança; soltar cada item comprometido, limpar a lista e emitir um único log PEGA com resultado, quantidade e IDs.
3. Expor no Inspector velocidade vertical (m/s), velocidade lateral (m/s) e giro (graus/s), com tooltip, limite não negativo e validação para valores finitos.
4. Exigir um Rigidbody no root do item. Ao confirmar posse, guardar o estado original dos colliders pertencentes à declaração, desligá-los e tornar o Rigidbody cinemático sem gravidade. Ao soltar, restaurar apenas os colliders que estavam ativos, habilitar gravidade e física, distribuir velocidades laterais ao redor do Actor e aplicar rotação em rad/s, convertendo o valor calibrável de graus/s.
5. Manter a identidade do Object Entry, disponibilidade para seleção/coleta e toda a validação atual de reserva. Itens nulos/destruídos não devem impedir a liberação dos demais.
6. Revisar os métodos tocados para confirmar que a mudança não introduz async, Task, corrotinas, callbacks por frame ou logs por frame.

**Acceptance**
- A lista do inventário fica vazia depois de um impacto válido e os mesmos objetos físicos voltam a ficar disponíveis.
- Resultado IgnoredUnavailable, IgnoredProtected ou IgnoredIncapacitated não causa descarte.
- Todos os itens carregados são soltos; múltiplos itens recebem direções laterais diferentes.
- A rotação usa a unidade esperada pela API do Rigidbody e os colliders preservam o estado de autoria.
- O evento e a assinatura são síncronos e não permanecem conectados depois que o componente é desabilitado.

## Task 2: Reduzir o tempo de coleta e configurar a cena de demonstração

**Files**
- Modify Assets/PEGA/Interactions/Runtime/ObjectEntry/PegaObjectEntryPickUpAction.cs
- Author Assets/PEGA/GameFlow/Mission/Scenes/Route/MissionRouteContent.unity through a temporary Unity Editor authoring script run with Unity CLI; remove that temporary script and its .meta afterward.

**Steps**
1. Alterar o default de executionDurationSeconds para 0.25f, mantendo a validação existente.
2. Pelo Editor CLI, localizar as duas ações de coleta da cena de demonstração, salvar 0.25 em cada instância e adicionar/configurar Rigidbody no root de cada item físico sem alterar seus IDs, colliders ou outros componentes.
3. Pelo mesmo authoring CLI, validar que ambos os objetos têm declaração, item físico, ação de coleta e Rigidbody e que os valores serializados persistidos são 0.25.
4. Reabrir a cena pelo Unity CLI e conferir o estado final salvo no disco.

**Acceptance**
- O default e as duas instâncias da cena usam 0.25 s.
- Os dois itens podem alternar entre estado cinemático guardado e estado dinâmico solto.
- O prefab de Player conserva sua capacidade de teste atual (5); o default de capacidade continua 1.

## Task 3: Importar, compilar e fechar o incremento

**Files**
- Review the five files changed in Tasks 1–2 and the approved spec; no changes to normative design artifacts.

**Steps**
1. Executar importação/compilação em batchmode com C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe, projeto D:\Projetos\PEGA e log em %TEMP%; usar -batchmode -nographics -projectPath -quit.
2. Verificar o log do Editor para erros de compilação/importação e confirmar os componentes/valores da cena com um comando CLI de leitura.
3. Fazer checagem estática de diff, whitespace, referências ao logger e ausência de async/Task/corrotinas na mudança.
4. Entregar ao usuário uma lista manual de Play Mode: coletar vários itens, receber golpe válido, observar dispersão, confirmar inventário vazio e recolher os mesmos itens; repetir durante proteção para confirmar que o golpe ignorado não solta itens.
5. Revisar o diff para excluir o arquivo de cena pessoal não rastreado e criar um commit focado no descarte por impacto e coleta rápida. Não enviar/push.

**Acceptance**
- O Unity CLI importa e compila sem erros.
- A checagem estática confirma que nenhuma operação assíncrona ou trabalho por frame foi introduzido.
- O commit contém somente os arquivos planejados da implementação e a documentação aprovada.
- A validação visual de Play Mode fica claramente identificada como manual, até ser observada no Editor.

## Risks and mitigations

- **Ordem de ciclo de vida entre componentes:** assinar em OnEnable, obter o componente no próprio root e cancelar a assinatura em OnDisable.
- **Colliders previamente desativados:** capturar seu estado no commit de posse e restaurá-lo individualmente.
- **Rigidbody em itens já existentes:** adicionar os componentes via Editor CLI à cena de demonstração e validar a composição salva.
- **Impactos ignorados:** filtrar pelo enum explícito, sem inferir pelo estado posterior do Actor.
- **Referências destruídas:** remover itens nulos durante o descarte e terminar a operação para os itens restantes.
- **Limite do teste sem execução Play Mode:** compilar pelo CLI e entregar passos manuais objetivos; não afirmar comportamento visual sem evidência.
