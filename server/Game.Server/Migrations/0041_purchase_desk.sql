-- What the page of support needs of the book of purchases (T-112).

-- A name of our own for each payment. The forms and the log of the admin page say this one: the store's key must be seen by nobody.
ALTER TABLE purchase_payments ADD COLUMN id uuid NOT NULL DEFAULT gen_random_uuid();
CREATE UNIQUE INDEX purchase_payments_id ON purchase_payments (id);
CREATE INDEX purchase_payments_held ON purchase_payments (paid_at) WHERE step = 2; -- nearly none, and the page lists them
CREATE INDEX purchase_payments_booked_at ON purchase_payments (booked_at);         -- the numbers of a day

-- The accounts for which a purchase in the sandbox counts, beside those in the settings. Only the admin page writes here.
CREATE TABLE purchase_testers (
    player_id uuid PRIMARY KEY REFERENCES players (id),
    marked_at timestamptz NOT NULL DEFAULT now()
);

-- All bought crystals on a date, without reading the ledger of everybody. Only who paid has such lines.
CREATE INDEX wallet_ledger_paid ON wallet_ledger (created_at) INCLUDE (player_id, change) WHERE item = 'crystals_paid';
