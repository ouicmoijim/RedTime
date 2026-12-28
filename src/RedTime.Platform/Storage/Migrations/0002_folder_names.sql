-- Émulateur : utiliser le nom du dossier quand le titre ne donne pas le jeu.
ALTER TABLE apps ADD COLUMN uses_folder_name INTEGER NOT NULL DEFAULT 0 CHECK (uses_folder_name IN (0, 1));
