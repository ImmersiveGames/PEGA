# Arquitetura de ataque e incapacidade no PEGA

**Data:** 2026-12-03
**Estado:** arquitetura aplicada no branch de refresh; Unity CLI compilou e o probe de arquitetura passou; Play Mode manual pendente
**Escopo:** Tackle e incapacitação compartilhados por Actors, inclusive Player e Dummies sem Animator.

## Decisão

A animação apresenta o resultado do gameplay; não decide quando o ataque acerta, quem é atingido, quanto dura a incapacidade ou quando o Actor volta a agir. O sistema é dividido em modelo de regras, mecanismos Unity, movimento e apresentação.

| Responsabilidade | Componente | Autoridade |
|---|---|---|
| Regras de um Actor | `PegaActorCombatModel` | Capacidade × Resistência, fases válidas, ações permitidas e proteção pós-recuperação |
| Relógios da incapacitação | `PegaActorCombatState` | Avança queda/sentar, incapacidade sentada e recuperação usando `CountdownTimer` e `TimerScheduler` do Foundations |
| Tentativa de ataque | `PegaActorAttackMechanic` | Consome intenção, conduz windup/active/recovery, identifica Actors e publica o resultado |
| Deslocamento | `PegaActorMovementMechanic` | Executa o knockback dentro do movimento do Actor |
| Feedback visual | `PegaActorAnimationPresenter` | Observa fase/evento de gameplay e aciona parâmetros do Animator |

Não há coroutine, `async`/`await`, pool, Animation Event, manager global de combate ou regra de hit no Animator.

## Ciclo do Actor atingido

1. Um contato válido é entregue ao `PegaActorCombatState` do alvo.
2. Se a Capacidade do atacante alcançar a Resistência do alvo, o modelo entra em `Knockdown` e bloqueia movimento, ataque e interação imediatamente.
3. O timer de knockback aplica o recuo depois de **0,2 s**, mantendo o gameplay em `Knockdown`.
4. Após **4,65 s**, configuráveis, o modelo entra em `Incapacitated`; esse intervalo representa a sequência atual de queda e sentar. O valor cobre os clips atuais de Rick e Petra e não depende deles para avançar.
5. Começa então o timer configurável de incapacidade sentada, atualmente **3 s**.
6. Ao expirar, o modelo entra em `Recovery`, o Presenter pode acionar `GetUp`, e o Actor continua sem ações por **1,4667 s**.
7. No fim da recuperação, as ações são liberadas e inicia uma proteção temporária contra novos ataques de **0,8 s**.

Se a Capacidade for menor que a Resistência, o resultado atual é apenas knockback; o alvo não entra em queda. Um Actor sem Animator percorre as mesmas fases de gameplay.

## Ciclo de ataque e hitbox

O ataque também tem fases de gameplay (`Ready`, `Windup`, `Active`, `Recovery`). Os valores atuais do Tackle são **0,3 s**, **0,18 s** e **0,72 s**. O Presenter inicia a animação na tentativa; os timers governam o acerto e a recuperação.

Cada Actor atacante referencia um `BoxCollider` filho configurável. Ele fica desativado como collider físico e define a forma que o mecanismo consulta com `Physics.OverlapBoxNonAlloc` durante a janela `Active`; o gizmo desenha essa mesma geometria. Todos os Actors reconhecidos que entrarem no volume podem ser atingidos uma vez por tentativa. O teste de linha de impacto ignora outros Actors, mas respeita obstáculos.

As consultas reutilizam buffers fixos. Em saturação, o código registra um aviso e usa o resultado completo como fallback. Isso preserva acerto correto em casos raros sem criar pool.

## Debug visual

- Caixa vermelha/laranja/amarela representa o volume do ataque fora da janela, no windup e no active; o último volume amostrado e os pontos de contato ficam visíveis por tempo configurável.
- Gizmos cianos desenham os colliders reais dos alvos. Uma esfera ciana pode ser o formato do collider do alvo, não o antigo volume radial do ataque.
- As pequenas esferas no ponto de contato são marcadores de debug. A região de ataque não usa mais `OverlapSphere` nem ângulo/range calculados por esfera.

## Configuração atual

Os valores estão serializados nos componentes de Actor e podem ser ajustados individualmente. Player, dummy atacante e dummy alvo usam o mesmo fluxo e os mesmos tempos de incapacitação. A duração **4,65 s** deve ser revisada se os clips de queda/sentar ou seus transitions forem alterados; a regra de gameplay continua funcional sem esses clips.

## Validação e limite

O probe temporário de Unity verifica compilação, fases do modelo, timers do Foundations sem Animator, configuração dos prefabs e remoção dos antigos Animation Events. Ele não substitui um teste manual de sensação do hitbox, sincronismo visual, deslocamento físico e aparência dos gizmos no Scene View.