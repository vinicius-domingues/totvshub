CREATE TABLE IF NOT EXISTS uso_funcionalidades (
    id SERIAL PRIMARY KEY,
    usuario VARCHAR(120) NOT NULL,
    data_hora TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    versao VARCHAR(30) NOT NULL DEFAULT '',
    acao VARCHAR(255) NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_uso_usuario ON uso_funcionalidades (usuario);
CREATE INDEX IF NOT EXISTS idx_uso_data_hora ON uso_funcionalidades (data_hora DESC);
CREATE INDEX IF NOT EXISTS idx_uso_versao ON uso_funcionalidades (versao);
CREATE INDEX IF NOT EXISTS idx_uso_acao ON uso_funcionalidades (acao);
