# Plano de implementação — encontrar a relíquia e fugir

**Objetivo.** Provar o ciclo central do assalto em um mapa pequeno: a missão identifica uma relíquia, os Larápios investigam cofres candidatos, alguém encontra e recolhe a relíquia e a fuga é confirmada ao cruzar uma saída válida com o item em posse. Os demais itens são valores secundários.

**Primeiro incremento.** Fazer a missão reconhecer a relíquia da vez usando um item físico existente. A identificação precisa funcionar sem NPC, cofre, rota de fuga ou motor de decisão. Depois dessa prova, o próximo marco é planejar a arquitetura de conhecimento dos NPCs. A composição de cofres, fuga e autonomia vem nas etapas seguintes.

**Base técnica.** PEGA em Unity `6000.6.10f1`, com autoragem via Unity CLI. A prova parte da Activity de Assalto e reaproveita as mecânicas existentes de movimento, inventário, pick-up e ataque.

## Contrato da prova

- A missão de teste tem **uma relíquia**, quatro cofres candidatos compartilhados, itens secundários espalhados e uma saída válida. Neste recorte, a cena de prova começa com a relíquia já guardada em um dos cofres. O esconderijo é configurado na montagem da cena, e a definição da missão guarda apenas a identidade da relíquia para esse objetivo. Em um incremento futuro, o Player escolhe o esconderijo durante a Preparação.
- **Identidade, localização e posse são fatos distintos.** Os Larápios podem saber qual item procuram e quais cofres são candidatos. A localização inicial pertence ao mundo da missão. O Larápio aprende o conteúdo do cofre quando o investiga. A primeira identificação válida pode anunciar à missão que a relíquia entrou em jogo. A posição e a posse continuam dependendo de evidência legítima.
- Durante a busca, cada Larápio parte de um ponto diferente e escolhe o **cofre alcançável mais próximo entre os candidatos ainda não investigados por ele**, pela distância caminhável. Depois de um desvio ou rota invalidada, a escolha usa a posição atual. Empates usam a identidade estável do cofre.
- Chegar a um cofre e investigá-lo são operações diferentes. O resultado da interação confirma a investigação e revela o conteúdo. Assim que houver uma oportunidade conhecida de obter a relíquia ou fugir com ela, visitar outros cofres deixa de ser uma condição de progresso.
- **Apenas a relíquia da missão cumpre o objetivo.** A posse precisa ser confirmada pelo inventário físico na travessia da saída. Perder a relíquia antes desse momento invalida a tentativa de cumprir o objetivo. O portador atual, quando conhecido, e o local em que o item caiu podem abrir novas opções de recuperação.
- Os perfis compartilham o objetivo e podem escolher caminhos diferentes. O **cauteloso** favorece evitar o Player e coletar valores secundários convenientes durante a busca. O **agressivo** favorece confrontar o Player quando isso ajuda a obter ou conservar a relíquia e seguir para a saída quando está com ela.
- Rodar os perfis separadamente para comparar as escolhas e juntos para verificar composição e disputa pelo mesmo item. Em uma execução conjunta, com uma única relíquia, o objetivo é concluído pelo Larápio que cruza a saída com ela.

## Responsabilidades

| Peça | Responsabilidade |
|---|---|
| Missão | Define a identidade da relíquia e resolve uma única ocorrência física na composição da missão de teste. A identidade fica fixa durante aquela execução. |
| Cofre | Guarda e revela o conteúdo pela interação válida. O POI identifica o lugar onde investigar. |
| Conhecimento do Larápio | Guarda o objetivo conhecido, os cofres investigados e evidências legítimas de descoberta, posição e posse. |
| Navegação | Calcula a distância caminhável aos candidatos e confirma chegada física. |
| Inventário, pick-up e combate | Confirmam posse, aquisição e queda do item por meio das mecânicas reais. |
| Saída | Confirma a travessia válida e consulta a posse real da relíquia naquele momento. |
| Decisão do Larápio | Usa conhecimento e resultados para escolher investigar, coletar, recuperar, evitar, confrontar ou fugir, conforme o recorte. A primeira etapa é independente de GOAP ou de outro seletor. |

## Etapas de implementação

### 1. Identificar a relíquia da missão

- [ ] Usar [PegaMissionDefinition](../../../Assets/PEGA/GameFlow/Mission/PegaMissionDefinition.cs) como primeiro ponto de autoria da identidade do objetivo principal. Configurar a identidade estável do item físico da missão de prova. Manter configuração de missão em asset e ocorrência física na composição em execução.
- [ ] Na inicialização da composição da prova, validar que a identidade configurada resolve **exatamente um** [item físico](../../../Assets/PEGA/Interactions/Runtime/ObjectEntry/PEGAObjectEntryPhysicalItem.cs). A validação deve distinguir configuração ausente, identidade desconhecida e ocorrência duplicada. Aplicar a obrigatoriedade da configuração à prova que usa relíquia, pois há definições anteriores sem esse dado.
- [ ] Usar a identidade para classificar um item como relíquia ou secundário. A classificação continua correta quando o item muda de posição, entra no inventário ou é solto. A configuração do objetivo fornece a identidade. Consultas de localização e posse pertencem aos sistemas que observam esses fatos.
- [ ] **Aceite.** Configurar dois itens físicos, A e B. Com A como alvo, só A é identificado como relíquia. Em uma nova execução, configurar B e verificar a inversão sem alterar os itens. Exercitar identidade ausente, sem correspondência e duplicada. Registrar o diagnóstico da configuração inválida no logger do PEGA e comprovar a etapa sem instanciar Larápios.

### 2. Planejar a arquitetura de conhecimento dos NPCs

**Base implementada.** [PegaMissionDefinition](../../../Assets/PEGA/GameFlow/Mission/PegaMissionDefinition.cs) configura a identidade. [PegaMissionRelicRuntime](../../../Assets/PEGA/GameFlow/Mission/PegaMissionRelicRuntime.cs) valida a ocorrência na Route e cria [PegaMissionRelicKnowledge](../../../Assets/PEGA/GameFlow/Mission/PegaMissionRelicKnowledge.cs) para a execução corrente. Essa leitura global contém a identidade e o estado da primeira descoberta. Um consumidor que chega mais tarde pode ler o estado corrente. Um consumidor já ativo pode reagir à notificação única de descoberta.

**Fronteira de publicação.** O registro na Route valida a configuração do mundo. Um produtor como a futura interação de investigação comunica a identificação observada do item físico. A Route aceita a descoberta somente para a ocorrência atual da relíquia. O fato global fica ativo até a execução terminar, mesmo se a relíquia mudar de lugar ou de portador.

**Próximo desenho.** Definir as leituras individuais e de gangue para o conhecimento inicial dos cofres e as observações de gameplay. Começar pelos fatos que a prova de cofres precisa.

| Fato | Fonte proposta | Alcance inicial a desenhar |
|---|---|---|
| Qual item é a relíquia desta missão | Definição da missão pelo registro da etapa 1. | Informação inicial da missão acessível aos Larápios. |
| Quais cofres são candidatos e onde ficam | Lista de conhecimento inicial montada na cena da prova. | Os dois Larápios recebem os mesmos quatro candidatos. Para o desenho final, avaliar como esse conhecimento prévio pertence à gangue. |
| Um cofre foi investigado e qual foi o resultado | Confirmação da interação de investigação. | Começa individual. O desenho precisa dizer em quais casos a gangue recebe esse resultado. |
| A relíquia foi identificada pela primeira vez | Descoberta legitimamente confirmada. | Fato global do contexto da missão. A descoberta só acontece uma vez por execução. |
| Onde a relíquia foi vista ou quem a carregava | Percepção ou resultado de uma interação autorizada. | Informação dinâmica com origem e validade próprias. A publicação da descoberta global preserva essa separação. |

- [ ] Comparar o desenho com os escopos **Individual**, **Gangue** e **Global** do [GDD](../../../PEGA%20GDD/GDD.md#conhecimento-da-gangue-e-informação-global). Usar o conhecimento que existia no `main` como referência para avaliar o que compensa reaproveitar.
- [ ] Definir o caminho de cada fato, da fonte ao consumidor, incluindo o carregamento do conhecimento inicial, uma consulta de leitura pela IA e a notificação quando um fato relevante muda. Reservar a exploração de passagens para um recorte posterior.
- [ ] **Aceite do plano de arquitetura.** Conseguir explicar e prever quatro casos: um Larápio nasce conhecendo os quatro cofres com conteúdo desconhecido, investiga um cofre sem encontrar a relíquia, outro identifica a relíquia pela primeira vez e um Larápio que entra mais tarde recebe somente os fatos atuais aos quais tem acesso.

### 3. Compor os cofres e provar descoberta e posse

- [ ] Definir quatro cofres candidatos usando o [marcador de POI existente](../../../Assets/PEGA/PointsOfInterest/PegaPointOfInterest.cs). Montar uma interação de investigação de cofre com um método de acesso para a prova. A inspeção da branch atual encontrou o marcador, mas ainda precisa de composição para guardar e revelar conteúdo.
- [ ] Montar a cena de prova com a relíquia já guardada em um dos cofres e os itens secundários espalhados. Antes da integração da IA, confirmar com interação manual ou teste de composição que um cofre sem a relíquia fornece esse resultado e o cofre correto revela a ocorrência configurada. A chegada ao marcador sozinha não revela conteúdo.
- [ ] Comprovar a transferência para o [inventário físico](../../../Assets/PEGA/Interactions/Runtime/PEGAActorPhysicalInventory.cs) pelo [pick-up existente](../../../Assets/PEGA/Interactions/Runtime/ObjectEntry/PegaObjectEntryPickUpAction.cs). Entre execuções, trocar o cofre na montagem da cena e repetir a descoberta usando o mesmo asset de missão e a mesma identidade da relíquia.
- [ ] **Aceite.** Cofre errado, cofre correto, posse da relíquia confirmada e posse de item secundário distinguida da posse do objetivo.

### 4. Fechar a prova de fuga com a relíquia

- [ ] Compor uma saída válida no mapa de prova. Na travessia, consultar o inventário do Actor pela identidade configurada e registrar o resultado para aquela execução.
- [ ] Testar quatro casos: atravessar com a relíquia, com apenas um secundário, vazio e após perder a relíquia no caminho. Nos três últimos, a travessia não cumpre o objetivo da prova.
- [ ] **Aceite.** O resultado só confirma fuga com a relíquia quando a travessia e a posse real são verificadas juntas.

### 5. Integrar autonomia e comparar os perfis

- [ ] Compor duas instâncias a partir do [prefab-base do Larápio](../../../Assets/PEGA/NPC/Larapios/Prefabs/PEGA_Larapio_Base.prefab), reaproveitando a [mecânica de movimento](../../../Assets/PEGA/Movement/Actor/PegaActorMovementMechanic.cs) e a [mecânica de ataque](../../../Assets/PEGA/Attacks/Runtime/PegaActorAttackMechanic.cs). Validar previamente os bindings disponíveis na [Activity de Assalto](../../../Assets/PEGA/GameFlow/Mission/Scenes/Activities/Activity_AssaultContent.unity).
- [ ] Integrar primeiro o ciclo individual de investigar, adquirir e fugir. Confirmar a escolha pelo menor percurso caminhável, a mudança de candidato após desvio e a retomada da busca quando a tentativa de obter a relíquia falhar. A arquitetura decisória pode ser definida depois de comprovados os contratos das etapas 1 a 3.
- [ ] Adicionar desvios por itens secundários, evasão e confronto para comparar os perfis. Na execução conjunta, validar que a descoberta usa a fonte autorizada e que a mesma relíquia só tem um portador por vez. Acompanhar no diagnóstico a escolha de cofre, as descobertas, a posse e o motivo da transição para fuga ou recuperação.
- [ ] **Aceite.** Cada perfil encontra e retira a relíquia em execução individual controlada. Na execução conjunta, os Larápios podem sair de pontos diferentes e disputar a oportunidade, com um único resultado de fuga com a relíquia.

## Evidências de verificação

| Checagem | Evidência esperada |
|---|---|
| Estática | Configuração da missão, identidade do item físico e separação entre definição, ocorrência e conhecimento. |
| Unity CLI | Importação, compilação e testes Edit Mode/Play Mode para configuração, descoberta, posse e saída, registrados por etapa. |
| Unity em jogo | Troca de cofre entre execuções, busca sem localização antecipada, perda da relíquia antes da saída e diferença observável entre os perfis. |

**Referência de gameplay.** A distinção entre objetivo principal e valores secundários, a localização inicial desconhecida pelos Larápios e a fuga por saída válida vêm do GDD do PEGA. [Objetivo principal e valores secundários](../../../PEGA%20GDD/GDD.md#objetivo-principal-e-valores-secundários) · [Encerramento do assalto](../../../PEGA%20GDD/GDD.md#encerramento-do-assalto)
