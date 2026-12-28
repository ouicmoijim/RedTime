-- Groupes créés par l'utilisateur. Une app peut être dans plusieurs groupes.
CREATE TABLE user_groups (
  id          INTEGER PRIMARY KEY,
  name        TEXT NOT NULL UNIQUE COLLATE NOCASE,
  adds_games  INTEGER NOT NULL DEFAULT 0 CHECK (adds_games IN (0, 1)), -- chaque nouveau jeu y entre
  created_utc INTEGER NOT NULL
);

CREATE TABLE user_group_apps (
  group_id INTEGER NOT NULL REFERENCES user_groups(id) ON DELETE CASCADE,
  app_id   INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  PRIMARY KEY (group_id, app_id)
) WITHOUT ROWID;

CREATE INDEX ix_group_apps_app ON user_group_apps (app_id);

-- Un jeu devient suivi quand l'agent le reconnaît, ou quand l'utilisateur le classe.
CREATE TRIGGER tr_apps_new_game AFTER INSERT ON apps
WHEN NEW.kind = 'game' AND NEW.status = 'tracked'
BEGIN
  INSERT OR IGNORE INTO user_group_apps (group_id, app_id) SELECT id, NEW.id FROM user_groups WHERE adds_games = 1;
END;

CREATE TRIGGER tr_apps_becomes_game AFTER UPDATE OF kind, status ON apps
WHEN NEW.kind = 'game' AND NEW.status = 'tracked' AND (OLD.kind <> 'game' OR OLD.status <> 'tracked')
BEGIN
  INSERT OR IGNORE INTO user_group_apps (group_id, app_id) SELECT id, NEW.id FROM user_groups WHERE adds_games = 1;
END;

-- Dernier programme vu pour cette app. Sert seulement à trouver son icône.
ALTER TABLE apps ADD COLUMN exe_path TEXT;

-- App fusionnée dans une autre. La ligne reste : l'agent peut encore s'y référer un instant.
ALTER TABLE apps ADD COLUMN merged_into INTEGER REFERENCES apps(id) ON DELETE CASCADE;

-- Jusqu'ici, l'interface n'existait qu'en français : une installation existante le reste.
INSERT INTO settings (key, value)
SELECT 'language', 'fr' WHERE EXISTS (SELECT 1 FROM apps);
