-- Ce qu'était une app avant d'être retirée du compteur. Son temps est gardé : elle peut revenir telle quelle.
-- NULL pour une app ignorée pour de bon, dont les sessions sont effacées.
ALTER TABLE apps ADD COLUMN removed_from TEXT CHECK (removed_from IN ('tracked', 'pending'));
