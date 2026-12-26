USE it_support_monitor;

INSERT INTO usuarios (id, nome, usuario, email, senha, perfil, ativo) VALUES
(1, 'Administrador Demo', 'admin', 'admin@example.test', '$2a$12$J8fX73qwkd3ATNqmMvkUBOsPcxpuHMeJQ2XY6oobjlzYHLB34097K', 'admin', 1),
(2, 'Usuário Demo', 'usuario', 'usuario@example.test', '$2b$12$AdEYUDDHAbW6sOC6WYorXecYCjeOugE3KStplHdyHPzWfJD8sqDTi', 'user', 1),
(3, 'Carla Exemplo', 'carla', 'carla@example.test', '$2b$12$tacpaVbtF.omNn6qKsbiluKZTrauWAxZ9U5yazk7nDLBinHwWnqNG', 'user', 1),
(4, 'Marcos Exemplo', 'marcos', 'marcos@example.test', '$2b$12$tacpaVbtF.omNn6qKsbiluKZTrauWAxZ9U5yazk7nDLBinHwWnqNG', 'user', 1),
(5, 'Ana Exemplo', 'ana', 'ana@example.test', '$2b$12$tacpaVbtF.omNn6qKsbiluKZTrauWAxZ9U5yazk7nDLBinHwWnqNG', 'user', 1),
(6, 'Equipe de Suporte Demo', 'suporte', 'suporte@example.test', '$2b$12$tacpaVbtF.omNn6qKsbiluKZTrauWAxZ9U5yazk7nDLBinHwWnqNG', 'user', 1)
ON DUPLICATE KEY UPDATE
    nome = VALUES(nome),
    senha = VALUES(senha),
    perfil = VALUES(perfil),
    ativo = VALUES(ativo);

INSERT INTO `status` (id, nome, descricao, cor) VALUES
(1, 'Aberto', 'Chamado registrado e aguardando triagem.', '#2563EB'),
(2, 'Em atendimento', 'Chamado em análise pela equipe de suporte.', '#0EA5E9'),
(3, 'Pendente', 'Aguardando informação ou ação do solicitante.', '#F59E0B'),
(4, 'Resolvido', 'Solução aplicada; aguardando encerramento.', '#10B981'),
(5, 'Fechado', 'Atendimento concluído.', '#64748B')
ON DUPLICATE KEY UPDATE
    descricao = VALUES(descricao),
    cor = VALUES(cor);

INSERT INTO categorias (id, nome, descricao) VALUES
(1, 'Acesso e contas', 'Contas, permissões e autenticação.'),
(2, 'Impressão', 'Impressoras, filas e digitalização.'),
(3, 'Estações de trabalho', 'Computadores, desempenho e periféricos.'),
(4, 'Rede e conectividade', 'Wi-Fi, rede local e acesso à internet.'),
(5, 'Software', 'Instalação e configuração de aplicativos.'),
(6, 'E-mail e colaboração', 'Correio eletrônico e ferramentas colaborativas.'),
(7, 'Equipamentos', 'Monitores, teclados e outros dispositivos.'),
(8, 'Sistemas de demonstração', 'Aplicações fictícias usadas nos exemplos.')
ON DUPLICATE KEY UPDATE descricao = VALUES(descricao);

INSERT INTO ocorrencias
    (id, titulo, descricao, solicitante_id, operador_id, responsavel_id, status_id, prioridade, data_abertura, data_atualizacao, data_fechamento)
VALUES
(1001, 'Conta bloqueada após tentativas de acesso', 'A conta de demonstração foi bloqueada depois de várias tentativas. Solicito a liberação e orientação para redefinir a senha.', 2, 6, 3, 1, 1, NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 1 HOUR, NULL),
(1002, 'Impressora não conclui a fila de impressão', 'Os documentos ficam pendentes na fila mesmo após reiniciar a impressora e o computador.', 3, 6, 4, 2, 2, NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 3 HOUR, NULL),
(1003, 'Computador com inicialização lenta', 'A inicialização da estação está levando vários minutos e os aplicativos demoram para abrir.', 4, 3, 6, 3, 2, NOW() - INTERVAL 4 DAY, NOW() - INTERVAL 1 DAY, NULL),
(1004, 'Conexão Wi-Fi instável na sala de reunião', 'A conexão desconecta durante chamadas de vídeo; outros dispositivos apresentam comportamento semelhante.', 5, 6, 3, 1, 0, NOW() - INTERVAL 6 DAY, NOW() - INTERVAL 2 HOUR, NULL),
(1005, 'Instalação do leitor de PDF', 'Solicito a instalação do leitor de PDF aprovado para abrir documentos de treinamento.', 2, 4, 6, 4, 4, NOW() - INTERVAL 8 DAY, NOW() - INTERVAL 2 DAY, NULL),
(1006, 'E-mails não aparecem no aplicativo', 'Mensagens recentes não estão sincronizando no aplicativo de e-mail, embora estejam disponíveis no acesso web.', 3, 6, 4, 3, 1, NOW() - INTERVAL 11 DAY, NOW() - INTERVAL 8 DAY, NULL),
(1007, 'Teclado com teclas intermitentes', 'Algumas teclas deixam de responder após alguns minutos de uso. O problema ocorre em mais de uma porta USB.', 4, 3, 6, 5, 2, NOW() - INTERVAL 15 DAY, NOW() - INTERVAL 12 DAY, NOW() - INTERVAL 12 DAY),
(1008, 'Acesso negado ao Portal Aurora', 'O sistema fictício Portal Aurora informa falta de permissão ao abrir a área de relatórios.', 5, 6, 3, 2, 1, NOW() - INTERVAL 18 DAY, NOW() - INTERVAL 16 DAY, NULL),
(1009, 'Monitor externo sem sinal', 'O monitor não apresenta imagem ao conectar pelo adaptador. O cabo foi testado em outra estação.', 2, 4, 6, 1, 2, NOW() - INTERVAL 22 DAY, NOW() - INTERVAL 19 DAY, NULL),
(1010, 'VPN de laboratório desconecta', 'A conexão VPN de demonstração encerra após alguns minutos e exige autenticação novamente.', 3, 6, 4, 4, 2, NOW() - INTERVAL 27 DAY, NOW() - INTERVAL 24 DAY, NULL),
(1011, 'Solicitação de acesso ao Catálogo Demo', 'Preciso de acesso somente de leitura ao catálogo de aplicações fictícias para concluir um treinamento.', 4, 3, 6, 3, 4, NOW() - INTERVAL 32 DAY, NOW() - INTERVAL 30 DAY, NULL),
(1012, 'Impressão com páginas em branco', 'A impressora produz páginas em branco em alguns trabalhos enviados pelo editor de texto.', 5, 6, 3, 2, 2, NOW() - INTERVAL 38 DAY, NOW() - INTERVAL 35 DAY, NULL),
(1013, 'Aplicativo de planilhas apresenta erro ao iniciar', 'Após uma atualização, o aplicativo de planilhas fecha antes de exibir a janela principal.', 2, 4, 6, 5, 1, NOW() - INTERVAL 45 DAY, NOW() - INTERVAL 41 DAY, NOW() - INTERVAL 41 DAY),
(1014, 'Sem acesso à pasta de treinamento', 'A pasta compartilhada de exemplos solicita credenciais repetidamente para o usuário autenticado.', 3, 6, 4, 1, 2, NOW() - INTERVAL 52 DAY, NOW() - INTERVAL 50 DAY, NULL),
(1015, 'Notebook aquece durante videoconferências', 'O equipamento aquece e reduz o desempenho durante reuniões longas com câmera ligada.', 4, 3, 6, 4, 1, NOW() - INTERVAL 60 DAY, NOW() - INTERVAL 56 DAY, NULL),
(1016, 'Cliente de e-mail solicita senha continuamente', 'O cliente de e-mail volta a pedir a senha mesmo depois de confirmar a autenticação.', 5, 6, 3, 3, 2, NOW() - INTERVAL 68 DAY, NOW() - INTERVAL 65 DAY, NULL),
(1017, 'Mouse sem fio perde conexão', 'O mouse desconecta de forma intermitente; a bateria foi substituída e o receptor foi reconectado.', 2, 4, 6, 2, 4, NOW() - INTERVAL 77 DAY, NOW() - INTERVAL 74 DAY, NULL),
(1018, 'Acesso lento ao painel de demonstração', 'O painel fictício demora para carregar gráficos, mesmo com conexão estável.', 3, 6, 4, 1, 1, NOW() - INTERVAL 86 DAY, NOW() - INTERVAL 83 DAY, NULL),
(1019, 'Configuração de impressora em novo computador', 'Solicito adicionar a impressora de rede ao computador de treinamento recém-configurado.', 4, 3, 6, 5, 2, NOW() - INTERVAL 95 DAY, NOW() - INTERVAL 90 DAY, NOW() - INTERVAL 90 DAY),
(1020, 'Áudio não funciona no headset', 'O sistema reconhece o headset, mas não reproduz áudio nem capta voz em chamadas de teste.', 5, 6, 3, 2, 1, NOW() - INTERVAL 105 DAY, NOW() - INTERVAL 101 DAY, NULL),
(1021, 'Falha ao atualizar aplicativo de inventário', 'O atualizador informa que não consegue substituir um arquivo. A instalação precisa ser verificada.', 2, 4, 6, 3, 0, NOW() - INTERVAL 116 DAY, NOW() - INTERVAL 112 DAY, NULL),
(1022, 'Rede cabeada não obtém endereço', 'A conexão Ethernet aparece ativa, mas a estação não recebe endereço de rede após reinicialização.', 3, 6, 4, 1, 1, NOW() - INTERVAL 128 DAY, NOW() - INTERVAL 124 DAY, NULL),
(1023, 'Solicitação de monitor adicional', 'Solicito verificar disponibilidade e compatibilidade de um segundo monitor para a estação.', 4, 3, 6, 4, 4, NOW() - INTERVAL 140 DAY, NOW() - INTERVAL 136 DAY, NULL),
(1024, 'Calendário compartilhado não atualiza', 'Alterações recentes no calendário de treinamento não aparecem para todos os participantes.', 5, 6, 3, 2, 2, NOW() - INTERVAL 153 DAY, NOW() - INTERVAL 150 DAY, NULL),
(1025, 'Espaço em disco próximo do limite', 'A unidade principal está quase cheia. Solicito identificar arquivos temporários que possam ser removidos com segurança.', 2, 4, 6, 1, 1, NOW() - INTERVAL 167 DAY, NOW() - INTERVAL 163 DAY, NULL),
(1026, 'Aplicativo de videoconferência sem câmera', 'A câmera funciona em outros aplicativos, mas não aparece como dispositivo disponível na ferramenta de reunião.', 3, 6, 4, 5, 2, NOW() - INTERVAL 182 DAY, NOW() - INTERVAL 178 DAY, NOW() - INTERVAL 178 DAY),
(1027, 'Redefinição de senha do usuário de treinamento', 'A senha expirou e o fluxo de redefinição não conclui a validação da conta.', 4, 3, 6, 3, 1, NOW() - INTERVAL 198 DAY, NOW() - INTERVAL 195 DAY, NULL),
(1028, 'Leitor de cartões não é reconhecido', 'O periférico aparece como dispositivo desconhecido após a troca de porta USB.', 5, 6, 3, 2, 2, NOW() - INTERVAL 215 DAY, NOW() - INTERVAL 211 DAY, NULL),
(1029, 'Tela azul durante inicialização', 'A estação reiniciou inesperadamente duas vezes durante a inicialização. O horário e os códigos foram anotados para análise.', 2, 4, 6, 1, 0, NOW() - INTERVAL 235 DAY, NOW() - INTERVAL 232 DAY, NULL),
(1030, 'Permissão para instalar complemento de navegador', 'Solicito validar e instalar um complemento de acessibilidade no perfil de treinamento.', 3, 6, 4, 4, 4, NOW() - INTERVAL 260 DAY, NOW() - INTERVAL 255 DAY, NULL)
ON DUPLICATE KEY UPDATE
    titulo = VALUES(titulo),
    descricao = VALUES(descricao),
    solicitante_id = VALUES(solicitante_id),
    operador_id = VALUES(operador_id),
    responsavel_id = VALUES(responsavel_id),
    status_id = VALUES(status_id),
    prioridade = VALUES(prioridade),
    data_abertura = VALUES(data_abertura),
    data_atualizacao = VALUES(data_atualizacao),
    data_fechamento = VALUES(data_fechamento);

INSERT IGNORE INTO ocorrencia_categorias (ocorrencia_id, categoria_id) VALUES
(1001, 1), (1002, 2), (1003, 3), (1004, 4), (1005, 5),
(1006, 6), (1007, 7), (1008, 8), (1009, 7), (1010, 4),
(1011, 1), (1012, 2), (1013, 5), (1014, 1), (1015, 3),
(1016, 6), (1017, 7), (1018, 8), (1019, 2), (1020, 7),
(1021, 5), (1022, 4), (1023, 7), (1024, 6), (1025, 3),
(1026, 5), (1027, 1), (1028, 7), (1029, 3), (1030, 5);

INSERT INTO comentarios (ocorrencia_id, usuario_id, comentario, data_criacao) VALUES
(1001, 6, 'Chamado recebido; vamos validar o fluxo de autenticação local.', NOW() - INTERVAL 1 HOUR),
(1002, 4, 'A fila foi revisada e a equipe está verificando o controlador da impressora.', NOW() - INTERVAL 3 HOUR),
(1004, 3, 'A coleta de informações de rede foi solicitada para comparar os pontos de acesso.', NOW() - INTERVAL 2 HOUR),
(1008, 6, 'A permissão do perfil de demonstração está sendo conferida.', NOW() - INTERVAL 16 DAY),
(1029, 4, 'O registro de eventos foi solicitado para análise da reinicialização.', NOW() - INTERVAL 232 DAY);
