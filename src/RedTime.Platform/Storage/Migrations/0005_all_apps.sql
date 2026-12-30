-- Toute app compte dès qu'elle est vue : plus aucune n'attend d'être classée.
-- La valeur 'pending' reste permise par la table, mais n'est plus jamais écrite.
UPDATE apps SET status = 'tracked' WHERE status = 'pending';
UPDATE apps SET removed_from = 'tracked' WHERE removed_from = 'pending';
