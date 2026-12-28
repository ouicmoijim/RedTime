-- Schéma décrit dans docs/PLAN.md, section 1.4.

CREATE TABLE apps (
  id            INTEGER PRIMARY KEY,
  kind          TEXT NOT NULL CHECK (kind IN ('game','software','emulator')),
  name          TEXT NOT NULL,
  status        TEXT NOT NULL CHECK (status IN ('tracked','pending','ignored')),
  counting_mode TEXT CHECK (counting_mode IN ('open','active')), -- NULL = défaut du type
  steam_appid   INTEGER UNIQUE,
  icon_file     TEXT,
  created_utc   INTEGER NOT NULL
);

CREATE TABLE app_matchers (
  id     INTEGER PRIMARY KEY,
  app_id INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  type   TEXT NOT NULL CHECK (type IN ('package','path','exe')),
  value  TEXT NOT NULL COLLATE NOCASE,
  UNIQUE (type, value)
);

CREATE TABLE title_rules (
  id              INTEGER PRIMARY KEY,
  emulator_app_id INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  pattern         TEXT NOT NULL,
  priority        INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE title_aliases (
  raw_title   TEXT PRIMARY KEY COLLATE NOCASE,
  game_app_id INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE
);

CREATE TABLE sessions (
  id            INTEGER PRIMARY KEY,
  app_id        INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  host_app_id   INTEGER REFERENCES apps(id) ON DELETE SET NULL, -- l'émulateur, s'il y a lieu
  start_utc     INTEGER NOT NULL,
  end_utc       INTEGER,          -- NULL = en cours
  last_seen_utc INTEGER NOT NULL,
  edited        INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE active_spans (
  id         INTEGER PRIMARY KEY,
  session_id INTEGER NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
  start_utc  INTEGER NOT NULL,
  end_utc    INTEGER
);

CREATE TABLE manual_entries (
  id          INTEGER PRIMARY KEY,
  app_id      INTEGER NOT NULL REFERENCES apps(id) ON DELETE CASCADE,
  source      TEXT NOT NULL CHECK (source IN ('manual','steam')),
  dating      TEXT NOT NULL CHECK (dating IN ('exact','range','undated')),
  seconds     INTEGER NOT NULL CHECK (seconds > 0),
  start_utc   INTEGER,            -- dating = 'exact'
  date_from   TEXT,               -- dating = 'range', AAAA-MM-JJ
  date_to     TEXT,
  note        TEXT,
  created_utc INTEGER NOT NULL
);

CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);

CREATE INDEX ix_sessions_range ON sessions (start_utc, end_utc);
CREATE INDEX ix_sessions_app   ON sessions (app_id, start_utc);
CREATE INDEX ix_spans_session  ON active_spans (session_id, start_utc);
CREATE UNIQUE INDEX ux_one_steam_import ON manual_entries (app_id) WHERE source = 'steam';
