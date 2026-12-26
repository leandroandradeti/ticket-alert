CREATE DATABASE IF NOT EXISTS it_support_monitor
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

USE it_support_monitor;

CREATE TABLE IF NOT EXISTS usuarios (
    id INT UNSIGNED NOT NULL AUTO_INCREMENT,
    nome VARCHAR(120) NOT NULL,
    usuario VARCHAR(50) NOT NULL,
    email VARCHAR(190) NOT NULL,
    senha VARCHAR(60) NOT NULL COMMENT 'Hash BCrypt; nunca armazenar senha em texto puro.',
    perfil ENUM('admin', 'user') NOT NULL DEFAULT 'user',
    ativo TINYINT(1) NOT NULL DEFAULT 1,
    data_criacao DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (id),
    UNIQUE KEY uq_usuarios_usuario (usuario),
    UNIQUE KEY uq_usuarios_email (email),
    KEY idx_usuarios_perfil_ativo (perfil, ativo)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `status` (
    id TINYINT UNSIGNED NOT NULL AUTO_INCREMENT,
    nome VARCHAR(40) NOT NULL,
    descricao VARCHAR(255) NOT NULL,
    cor CHAR(7) NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY uq_status_nome (nome)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS ocorrencias (
    id INT UNSIGNED NOT NULL AUTO_INCREMENT,
    titulo VARCHAR(180) NOT NULL,
    descricao TEXT NOT NULL,
    solicitante_id INT UNSIGNED NOT NULL,
    operador_id INT UNSIGNED NULL,
    responsavel_id INT UNSIGNED NULL,
    status_id TINYINT UNSIGNED NOT NULL,
    prioridade TINYINT UNSIGNED NOT NULL COMMENT '0=crítica, 1=alta, 2=normal, 4=baixa.',
    data_abertura DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    data_atualizacao DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    data_fechamento DATETIME NULL,
    PRIMARY KEY (id),
    KEY idx_ocorrencias_status_abertura (status_id, data_abertura),
    KEY idx_ocorrencias_solicitante_status (solicitante_id, status_id),
    KEY idx_ocorrencias_operador_status (operador_id, status_id),
    KEY idx_ocorrencias_responsavel_status (responsavel_id, status_id),
    KEY idx_ocorrencias_prioridade_abertura (prioridade, data_abertura),
    CONSTRAINT chk_ocorrencias_prioridade CHECK (prioridade IN (0, 1, 2, 4)),
    CONSTRAINT fk_ocorrencias_solicitante FOREIGN KEY (solicitante_id)
        REFERENCES usuarios (id) ON UPDATE CASCADE ON DELETE RESTRICT,
    CONSTRAINT fk_ocorrencias_operador FOREIGN KEY (operador_id)
        REFERENCES usuarios (id) ON UPDATE CASCADE ON DELETE SET NULL,
    CONSTRAINT fk_ocorrencias_responsavel FOREIGN KEY (responsavel_id)
        REFERENCES usuarios (id) ON UPDATE CASCADE ON DELETE SET NULL,
    CONSTRAINT fk_ocorrencias_status FOREIGN KEY (status_id)
        REFERENCES `status` (id) ON UPDATE CASCADE ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS comentarios (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    ocorrencia_id INT UNSIGNED NOT NULL,
    usuario_id INT UNSIGNED NOT NULL,
    comentario TEXT NOT NULL,
    data_criacao DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (id),
    KEY idx_comentarios_ocorrencia_data (ocorrencia_id, data_criacao),
    KEY idx_comentarios_usuario (usuario_id),
    CONSTRAINT fk_comentarios_ocorrencia FOREIGN KEY (ocorrencia_id)
        REFERENCES ocorrencias (id) ON UPDATE CASCADE ON DELETE CASCADE,
    CONSTRAINT fk_comentarios_usuario FOREIGN KEY (usuario_id)
        REFERENCES usuarios (id) ON UPDATE CASCADE ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS categorias (
    id INT UNSIGNED NOT NULL AUTO_INCREMENT,
    nome VARCHAR(80) NOT NULL,
    descricao VARCHAR(255) NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY uq_categorias_nome (nome)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS ocorrencia_categorias (
    ocorrencia_id INT UNSIGNED NOT NULL,
    categoria_id INT UNSIGNED NOT NULL,
    PRIMARY KEY (ocorrencia_id, categoria_id),
    KEY idx_ocorrencia_categorias_categoria (categoria_id, ocorrencia_id),
    CONSTRAINT fk_ocorrencia_categorias_ocorrencia FOREIGN KEY (ocorrencia_id)
        REFERENCES ocorrencias (id) ON UPDATE CASCADE ON DELETE CASCADE,
    CONSTRAINT fk_ocorrencia_categorias_categoria FOREIGN KEY (categoria_id)
        REFERENCES categorias (id) ON UPDATE CASCADE ON DELETE RESTRICT
) ENGINE=InnoDB;
