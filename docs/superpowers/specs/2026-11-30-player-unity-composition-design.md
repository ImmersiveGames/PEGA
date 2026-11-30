# Composição Unity do Player PEGA

## Intenção
Completar a composição estrutural do Player em `codex/pega-0.2.0-refrash`, mantendo a admissão e o ciclo de vida do Immersive Framework. O objetivo desta etapa é ter visual, Animator e colisão Unity sem reintroduzir scripts de gameplay PEGA.

## Estado atual e contexto
`PEGA_PlayerActorRuntimeHost` contém a declaração de Actor, o sujeito de câmera e os mounts de visual/câmera, mas não possui `CharacterController`. Os `ActorProfile` de Petra e Rick têm apenas um BaseContentPart `visual` apontando diretamente para seus FBXs. O projeto já contém os FBXs, clips e Animator Controllers Unity de Petra e Rick em `Assets/PEGA/Arts/3D Models/Characters/Player`.

No `main` antigo, a parte `visual` apontava para um prefab de modelo, a animação era entregue por um presenter PEGA separado e o host tinha um `CharacterController`. Os wrappers antigos não estão neste branch e incluem componentes PEGA; por isso, a composição nova reutiliza apenas os modelos e assets Unity de arte.

## Desenho escolhido
Criar um prefab visual limpo por personagem, com o modelo importado como filho e exatamente um `Animator` Unity configurado com o controller já existente para aquele modelo. Atualizar o BaseContentPart `visual` de cada ActorProfile para apontar para o novo prefab. Não criar um BaseContentPart `animation`: o controller fica atribuído diretamente ao Animator Unity do prefab visual.

Adicionar `CharacterController` Unity à raiz de `PEGA_PlayerActorRuntimeHost`, usando como ponto inicial as dimensões do host do `main`: altura 2, raio 0.5, centro `(0, 1, 0)`, step offset 0.3, skin width 0.08 e slope limit 45. Root motion fica desativado para manter o corpo físico independente do visual.

Manter os componentes oficiais do Framework necessários à sessão, materialização e câmera. Não adicionar scripts C# PEGA, asmdefs, Presenter de animação PEGA ou movimento. A Entry continua sem materializar Actor; a Preparação continua projetando P1.

## Animação e limites
Os controllers existentes têm estados e parâmetros próprios. Sem script de gameplay, o estado inicial do controller pode tocar, mas movimento e transições dependentes de parâmetros não serão dirigidos nesta etapa. `CharacterController` fornece a forma de colisão; não move o personagem por conta própria.

## Alternativas
- Reaproveitar os Animator Controllers e clips Unity já presentes em `Arts`, envolvendo cada FBX num prefab visual limpo. **Escolhida:** mantém o conteúdo existente e atende à restrição de não adicionar script PEGA.
- Criar controllers novos a partir dos clips. Não escolhida porque duplicaria conteúdo e redesenharia estados sem requisito para esta etapa.

## Verificação
Importar e compilar com Unity CLI; confirmar cada prefab tem um Animator ativo com Avatar e controller corretos, que cada perfil aponta para o prefab esperado, que o host possui apenas o CharacterController planejado, e que Petra/Rick continuam materializando na Preparação.