# Eventos de animação no combate PEGA

**Data:** 2026-12-02  
**Estado:** Implementação aplicada; importação e Play Mode pendentes  
**Escopo:** sincronizar o impacto do Tackle e o knockback da queda por marcadores Unity, mantendo regras e movimento no gameplay.

## Decisão

O Animation Event define o quadro em que o impacto visual acontece. Ele não decide se o golpe acerta, se incapacita o alvo ou qual deslocamento será aplicado. Essas regras permanecem em `PegaActorAttackMechanic`, `PegaActorCombatState` e `PegaActorMovementMechanic`.

Sem Presenter/Animator, o Tackle resolve imediatamente e Actors sem apresentação de queda recebem o knockback diretamente. Quando uma animação de queda começa, o pedido de knockback fica pendente até o evento `ApplyPendingKnockback`. Se o clip terminar sem emitir o evento, o pedido é descartado; não há deslocamento atrasado.

Não foram introduzidos `async`/`await`, coroutines, pools, scheduler ou manager global para essa sincronização. O Presenter ainda consulta estados do Animator apenas para liberar o gate de recuperação e encerrar o lock do Tackle; esse polling não determina o instante de impacto.

## Fluxos

### Tackle

1. O Presenter inicia a animação e registra o ID da tentativa.
2. O clipe emite `TackleImpact` no quadro de contato.
3. O relay chama `PegaActorAttackMechanic.NotifyTackleImpact`, que amostra pose/direção naquele instante e consulta o volume de ataque.
4. Se não houver Animator/Presenter, o mecanismo resolve o golpe de forma imediata. Se a animação iniciar mas não emitir o evento, a tentativa termina como miss; um watchdog encerra o lock sem produzir acerto.

### Actor atingido

1. O gameplay aplica o resultado do golpe e incapacita o alvo conforme Capacidade × Resistência.
2. O Presenter inicia `Knockdown` e o estado mantém um pedido de knockback.
3. O clipe de queda emite `ApplyPendingKnockback` quando o corpo já começou a cair.
4. O relay encaminha o evento a `PegaActorCombatState`, que consome o pedido uma vez; `PegaActorMovementMechanic` executa o deslocamento.
5. Se a animação terminar sem marcador, o pedido é descartado e registrado. Se não houver apresentação animada, aplica-se imediatamente.

## Relay e composição

`PegaActorAnimationPresenter` reside no host do Actor e o `Animator` fica dentro da composição visual. Por isso, o Presenter adiciona/vincula `PegaActorAnimationEventRelay` ao GameObject do Animator em runtime. O relay expõe os callbacks públicos usados pelos clips e encaminha para o Presenter; ele não contém regras de combate.

## Clips e posição inicial dos marcadores

- Tackle compartilhado: `Assets/PEGA/Arts/3D Models/Characters/Player/Rick Ronda/Animations/Ataques/Tackle.anim`, evento `TackleImpact` em **0,48 s**.
- Queda da Petra: `Assets/PEGA/Arts/3D Models/Characters/Player/Rick Ronda/Animations/Quedas/Stumble Backwards.anim`, evento `ApplyPendingKnockback` em **0,20 s**.
- Queda do Rick: `Assets/PEGA/Arts/3D Models/Characters/Player/Rick Ronda/Animations/Quedas/Fall Flat.anim`, evento `ApplyPendingKnockback` em **0,20 s**.

Os tempos são pontos de partida, não valores finais. Ajuste cada marcador no Animation window após observar o contato/começo da queda no Editor. Ambos os controladores compartilham o Tackle e usam clips diferentes para Knockdown.

O Gizmo deve continuar distinguindo a área atual do Actor da posição amostrada no impacto. O `Animator` usa `Apply Root Motion` desligado; o Tackle anima a apresentação e sincroniza a consulta do golpe, mas não move fisicamente o host nem seu `CharacterController`.

## Arquivos de implementação

- `Assets/PEGA/Presentation/Actor/PegaActorAnimationEventRelay.cs`: relay dos dois callbacks.
- `Assets/PEGA/Presentation/Actor/PegaActorAnimationPresenter.cs`: vincula o relay, inicia animações e encaminha os marcadores.
- `Assets/PEGA/Attacks/Runtime/PegaActorAttackMechanic.cs`: resolve o Tackle no evento ou imediatamente sem timing animado; eventos ausentes não geram hits temporizados.
- `Assets/PEGA/Actors/Runtime/PegaActorCombatState.cs`: mantém/consome um pedido de knockback e limpa o pedido cancelado ou sem marcador.
- Os três clips listados acima contêm os marcadores serializados.

## Validação

A validação pelo Unity CLI foi tentada, mas o Editor encerrou com código **198** porque não havia uma licença Unity válida no ambiente. Portanto, não ocorreu importação dos assets ou teste em Play Mode. A revisão estática confirmou os nomes dos callbacks nos clips, no relay e no Presenter, além da ligação ao gameplay. Isso não comprova execução no Unity.

Quando o Editor estiver disponível, verificar:

- os três clips importam sem aviso de callback ausente;
- o Tackle acerta no quadro em que há contato visual, parado e em movimento;
- o knockback inicia depois da queda começar, em Petra e Rick;
- reposicionar cada evento altera apenas o timing visual, sem mudar o resultado do golpe;
- Actors sem Presenter/Animator continuam com o caminho imediato;
- cada knockback é consumido uma vez e não sobra pedido se a apresentação for cancelada.

## Referências consultadas

### Unity

- [Unity 6.6 — Add an Animation Event](https://docs.unity.com/en-us/engine/6000.6/manual/animation-section/animation-mecanim/animation-clips/animation-editor-guide/script-animation-window-event): marca um ponto na timeline do clipe para chamar uma função.
- [Unity 6.6 — Events on imported animation clips](https://docs.unity.com/en-us/engine/6000.6/manual/animation-section/animation-mecanim/animation-clips/animation-events-on-imported-clips): documentação de eventos em clipes importados.
- [Unity 6.6 — AnimationEvent API](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/animationevent): evento encaminhado a um método de componente no GameObject do Animator.
- [Unity 6.0 — Event function execution order](https://docs.unity3d.com/6000.0/Documentation/Manual/ExecutionOrder.html): posiciona Animation Events na avaliação de animação; não é necessário criar uma rotina assíncrona para o marcador.
- [Unity 6.0 — StateMachineBehaviour.OnStateEnter](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/StateMachineBehaviour.OnStateEnter.html): alternativa baseada na entrada em estado, menos precisa para autorar um quadro específico do clip.

### Exemplos de jogos e projetos

- [BOXXIng 2.5D, projeto público em Unity 6.3](https://github.com/Mehran579/BOXXIng-2.5d): exemplo de projeto que documenta eventos de animação para ativar hitboxes e liberar movimento durante knockback; não é apresentado como padrão universal de jogos comerciais.
- [GDC — Animation Bootcamp: Fluid and Powerful Animation within Frame Restrictions](https://gdcvault.com/play/1020575/): conversa sobre timing e quadros-chave em *Skullgirls* e outros jogos; referência de autoria, não uma implementação específica de Unity.