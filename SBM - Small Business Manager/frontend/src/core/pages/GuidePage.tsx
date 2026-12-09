import { Link, useLocation } from 'react-router-dom'
import { useOptionalFoodBusinessWorkspace } from '../../apps/shared/FoodBusinessWorkspace'

const guideSections = [
    { id: 'inicio', title: '1. Começar a utilizar' },
    { id: 'painel', title: '2. Painel' },
    { id: 'produtos', title: '3. Produtos' },
    { id: 'clientes', title: '4. Clientes' },
    { id: 'encomendas', title: '5. Encomendas' },
    { id: 'agenda', title: '6. Agenda e provas' },
    { id: 'producao', title: '7. Produção' },
    { id: 'stock', title: '8. Stock e desperdício' },
    { id: 'vendas', title: '9. Vendas e lucros' },
    { id: 'notifications', title: '10. Notificações ntfy' },
    { id: 'offline', title: '11. Utilização sem ligação' },
    { id: 'boas-praticas', title: '12. Boas práticas' }
]

export default function GuidePage({ adminMode = false }: { adminMode?: boolean }) {
    const workspace = useOptionalFoodBusinessWorkspace()
    const location = useLocation()
    const businessName = workspace?.name ?? 'Padaria'
    const productExamples = workspace?.productExamples ?? 'pães, bolos e produtos de padaria'
    const inventoryItemPlural = workspace?.inventoryItemPlural.toLowerCase() ?? 'insumos'
    const productionTitle = workspace?.productionTitle.toLowerCase() ?? 'produção'
    const rootPath = location.pathname.startsWith('/admin/businesses/')
        ? location.pathname.replace(/\/guide$/, '')
        : adminMode ? '/admin' : `/${workspace?.slug ?? (location.pathname.startsWith('/pastry/') ? 'pastry' : 'bakery')}`
    const areaLink = (path: string, label: string) => adminMode && !workspace
        ? <strong>{label}</strong>
        : <Link to={`${rootPath}/${path}`}>{label}</Link>

    return (
        <div style={{ maxWidth: 1100, margin: '0 auto', padding: 'var(--space-8)' }}>
            <header style={{ marginBottom: 'var(--space-8)' }}>
                <Link to={adminMode ? '/admin' : rootPath} className="text-muted">
                    {adminMode ? '← Voltar à administração' : '← Voltar ao painel'}
                </Link>
                <h1 style={{ marginTop: 'var(--space-4)' }}>Guia de utilização · {businessName}</h1>
                <p className="text-muted">
                    Instruções práticas para configurar o espaço, organizar o trabalho diário e interpretar os alertas.
                    {adminMode && ' Inclui também as operações da administração da plataforma.'}
                </p>
            </header>

            <section className="surface-card" style={{ padding: 'var(--space-6)', marginBottom: 'var(--space-6)' }}>
                <h2>Neste guia</h2>
                <nav aria-label="Índice do guia" style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 'var(--space-2)' }}>
                    {guideSections.map((section) => (
                        <a key={section.id} href={`#${section.id}`}>{section.title}</a>
                    ))}
                    {adminMode && <a href="#administracao">Administração da plataforma</a>}
                </nav>
            </section>

            <div style={{ display: 'grid', gap: 'var(--space-4)' }}>
                <section id="inicio" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>1. Começar a utilizar</h2>
                    <ol>
                        <li>Inicie sessão com o email e a palavra-passe fornecidos pelo administrador.</li>
                        <li>Se for solicitado, configure o Google Authenticator: leia o QR code numa aplicação autenticadora e confirme o código de seis dígitos.</li>
                        <li>Na seleção de espaços, abra {businessName}. Só aparecem dados dos espaços aos quais a sua conta tem acesso.</li>
                        <li>Use o menu lateral para alternar entre as áreas de trabalho. Em ecrãs pequenos, abra o menu pelo botão no topo.</li>
                    </ol>
                    <p>Se não vir o espaço esperado, peça ao administrador que confirme o acesso da sua conta. Não partilhe a palavra-passe nem códigos de autenticação.</p>
                </section>

                <section id="painel" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>2. Painel</h2>
                    <p>Comece o dia pelo painel. Os indicadores resumem encomendas de hoje, marcações pendentes, faturação e alertas de stock. Consulte também o plano de produção e os próximos agendamentos.</p>
                    <p>Um alerta de stock baixo significa que a quantidade registada atingiu o limite mínimo configurado. Abra {areaLink('inventory', 'Stock')} para confirmar a quantidade e registar a reposição.</p>
                </section>

                <section id="produtos" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>3. Produtos</h2>
                    <ol>
                        <li>Em {areaLink('products', 'Produtos')}, crie cada produto com nome, categoria, SKU, unidade, preço de venda e custo de produção.</li>
                        <li>Preencha a informação de alergénios e indique quando o produto é vegan; confirme os dados antes de os disponibilizar para encomendas.</li>
                        <li>Registe o custo de produção diretamente no produto.</li>
                        <li>Edite o produto quando o preço mudar. Produtos descontinuados podem ser removidos da listagem sem apagar o histórico associado.</li>
                    </ol>
                    <p>Exemplos para este espaço: {productExamples}.</p>
                </section>

                <section id="clientes" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>4. Clientes</h2>
                    <p>Em {areaLink('customers', 'Clientes')}, procure pelo nome, email ou telefone. Registe os dados de contacto e notas úteis, como preferências, alergias ou datas especiais. Os pontos de fidelidade são apresentados no registo do cliente.</p>
                    <p>Confirme o contacto antes de usar os dados para uma encomenda ou comunicação.</p>
                </section>

                <section id="encomendas" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>5. Encomendas</h2>
                    <ol>
                        <li>Em {areaLink('orders', 'Encomendas')}, crie um pedido e selecione o cliente, os produtos e as quantidades.</li>
                        <li>Escolha levantamento ou entrega. Para entrega, preencha a morada; em ambos os casos confirme a data e hora combinadas.</li>
                        <li>Acrescente instruções importantes, por exemplo alergias, personalização ou detalhes de levantamento.</li>
                        <li>Acompanhe o pedido pelos filtros e atualize o estado à medida que avança: pendente, confirmado, em preparação, pronto ou entregue.</li>
                    </ol>
                    <p>Verifique o total e a data prometida antes de confirmar qualquer pedido com o cliente.</p>
                </section>

                <section id="agenda" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>6. Agenda e provas</h2>
                    <p>Em {areaLink('appointments', 'Agenda &amp; Provas')}, navegue até à data pretendida, escolha o serviço e consulte os horários disponíveis. A disponibilidade é calculada para evitar sobreposições.</p>
                    <p>Registe o cliente, o horário e o motivo da marcação (por exemplo prova de sabores, reunião ou detalhes de um evento). Confirme ou cancele a marcação a partir da agenda e mantenha o estado atualizado.</p>
                </section>

                <section id="producao" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>7. Produção</h2>
                    <ol>
                        <li>Em {areaLink('production', productionTitle)}, escolha o dia, o produto e a quantidade planeada; registe também o horário e as notas do processo.</li>
                        <li>Consulte as sugestões de produção quando disponíveis. São recomendações baseadas no histórico de vendas e em fatores como o dia da semana e o clima; reveja-as antes de as aplicar ao plano.</li>
                        <li>Atualize a quantidade produzida e o estado do plano durante o trabalho.</li>
                        <li>Registe manualmente no Stock os consumos de matérias-primas da produção.</li>
                    </ol>
                </section>

                <section id="stock" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>8. Stock e desperdício</h2>
                    <p>Em {areaLink('inventory', `Stock & ${inventoryItemPlural}`)}, consulte quantidades, unidades, alertas mínimos e validades. Use o filtro de stock baixo para priorizar reposições.</p>
                    <ul>
                        <li>Registe entradas para compras, saídas para consumo, desperdício para perdas e ajustes manuais para corrigir diferenças contadas.</li>
                        <li>Inclua uma descrição clara em cada movimento para manter um histórico compreensível.</li>
                        <li>Registe quebras e respetivos motivos para acompanhar o custo das perdas.</li>
                    </ul>
                </section>

                <section id="vendas" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>9. Vendas e lucros</h2>
                    <p>Em {areaLink('financial', 'Vendas & Lucros')}, consulte a evolução diária, os totais e os métodos de pagamento. Para importar vendas da caixa, carregue um ficheiro CSV, XLSX ou PDF pesquisável.</p>
                    <ol>
                        <li>Revise as linhas importadas e associe os nomes do ficheiro aos produtos correspondentes.</li>
                        <li>Confirme datas, quantidades, valores e métodos de pagamento; corrija correspondências antes de continuar.</li>
                        <li>Confirme a importação apenas depois de validar o resumo. O lucro estimado depende dos custos de produção definidos nos produtos.</li>
                    </ol>
                </section>

                <section id="notifications" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>10. Notificações ntfy</h2>
                    <p>O administrador da plataforma configura o servidor ntfy e o tópico de cobrança. Em {areaLink('notifications', 'Configurações')}, cada empresa guarda o seu tópico e pode enviar uma notificação de teste. Na app ntfy, subscreva os tópicos nos dispositivos que devem receber alertas.</p>
                    <p>O servidor verifica aproximadamente a cada minuto os alertas de stock baixo e produtos disponíveis marcados com desconto de dia anterior (no máximo uma vez por dia), além dos eventos de início/fim definidos nos planos. Os lembretes de marcação são opcionais e notificam a empresa uma hora antes quando a marcação é criada online. Produtos a perecer são identificados pelo sinalizador de desconto, não por leitura automática da data de validade.</p>
                    <p>O histórico mostra notificações agendadas e os resultados dos envios. Um estado aceite confirma que a API recebeu o pedido, não que o dispositivo apresentou a notificação.</p>
                </section>

                <section id="offline" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>11. Utilização sem ligação</h2>
                    <p>O indicador de sincronização no topo mostra o estado da ligação e das alterações pendentes. Algumas operações de leitura podem usar dados guardados anteriormente; certas alterações podem ficar na fila até a ligação regressar.</p>
                    <ul>
                        <li>Quando a ligação voltar, aguarde a sincronização antes de repetir a mesma operação.</li>
                        <li>Se uma alteração ficar marcada como falhada ou em conflito, reveja os dados e o estado atual no servidor antes de a tentar novamente.</li>
                        <li>Operações dependentes de validação em tempo real, como disponibilidade de horários e alguns envios, não são concluídas offline.</li>
                    </ul>
                </section>

                <section id="boas-praticas" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                    <h2>12. Boas práticas</h2>
                    <ul>
                        <li>Registe movimentos de stock no momento em que ocorrem e mantenha as quantidades atualizadas.</li>
                        <li>Confirme datas, quantidades, moradas, alergénios e contactos antes de guardar pedidos ou marcações.</li>
                        <li>Não partilhe a conta: cada pessoa deve usar as credenciais e permissões atribuídas à sua própria conta.</li>
                        <li>Termine a sessão em dispositivos partilhados e contacte o administrador se perder acesso ou suspeitar de uso indevido.</li>
                    </ul>
                </section>

                {adminMode && (
                    <section id="administracao" className="surface-card" style={{ padding: 'var(--space-6)' }}>
                        <h2>Administração da plataforma</h2>
                        <details>
                            <summary>Contas, bloqueio e acessos</summary>
                            <ol>
                                <li>Crie ou edite contas na secção de contas. Para editar uma conta existente, deixe a palavra-passe em branco para a manter.</li>
                                <li>Use <strong>Bloquear acesso</strong> para suspender o acesso sem eliminar a conta. O registo, os dados empresariais e as permissões ficam preservados; novos inícios de sessão e renovações são recusados e as sessões de renovação existentes são revogadas.</li>
                                <li>Use <strong>Restaurar acesso</strong> para reativar a conta. Não é necessário recriar a conta nem voltar a conceder as permissões empresariais.</li>
                                <li>Use a concessão ou revogação de acesso empresarial para gerir separadamente quais espaços a conta pode abrir. Bloquear a conta inteira não remove esses acessos.</li>
                                <li>Ative Google Authenticator para administradores da plataforma. A última conta de administrador ativa não pode ser desativada nem rebaixada.</li>
                            </ol>
                            <p>Eliminar uma conta é uma ação permanente e diferente de bloquear o acesso. Prefira o bloqueio quando a intenção for suspender temporariamente uma conta.</p>
                            <p>Os tokens de acesso já emitidos podem continuar válidos até à respetiva expiração; novos inícios de sessão e renovações são recusados após o bloqueio.</p>
                        </details>
                        <details>
                            <summary>Empresas e operação administrativa</summary>
                            <ul>
                                <li>Crie uma empresa com nome, identificador único e conta proprietária.</li>
                                <li>Transfira a propriedade apenas para uma conta ativa e confirme a seleção antes de continuar.</li>
                                <li>Desativar uma empresa suspende o espaço empresarial; não equivale a bloquear a conta do utilizador nem a eliminar os dados.</li>
                                <li>Abra a área de gestão da empresa para consultar ou administrar os respetivos dados operacionais.</li>
                            </ul>
                        </details>
                    </section>
                )}
            </div>
        </div>
    )
}
