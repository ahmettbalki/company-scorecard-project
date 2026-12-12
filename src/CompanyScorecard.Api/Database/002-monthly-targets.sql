BEGIN;

ALTER TABLE monthly_targets
    ADD COLUMN revision bigint NOT NULL DEFAULT 1 CHECK (revision > 0);

CREATE TABLE monthly_target_history (
    organization_id uuid NOT NULL,
    month date NOT NULL,
    revision bigint NOT NULL CHECK (revision > 0),
    previous_amount numeric(19,4) CHECK (previous_amount >= 0),
    amount numeric(19,4) NOT NULL CHECK (amount >= 0 AND amount IS DISTINCT FROM previous_amount),
    actor_id uuid NOT NULL,
    actor_email text NOT NULL,
    changed_at timestamptz NOT NULL,
    PRIMARY KEY (organization_id, month, revision),
    FOREIGN KEY (organization_id, month) REFERENCES monthly_targets (organization_id, month)
);

GRANT SELECT, INSERT (organization_id, month, amount) ON monthly_targets TO pilot_target_writer;
GRANT UPDATE (amount, revision) ON monthly_targets TO pilot_target_writer;
GRANT SELECT, INSERT ON monthly_target_history TO pilot_target_writer;

CREATE POLICY targets_writer_scope ON monthly_targets TO pilot_target_writer
    USING (organization_id = NULLIF(current_setting('scorecard.organization_id', true), '')::uuid)
    WITH CHECK (organization_id = NULLIF(current_setting('scorecard.organization_id', true), '')::uuid);

ALTER TABLE monthly_target_history ENABLE ROW LEVEL SECURITY;
CREATE POLICY target_history_reader_scope ON monthly_target_history FOR SELECT TO pilot_target_writer
    USING (organization_id = NULLIF(current_setting('scorecard.organization_id', true), '')::uuid);
CREATE POLICY target_history_writer_scope ON monthly_target_history FOR INSERT TO pilot_target_writer
    WITH CHECK (organization_id = NULLIF(current_setting('scorecard.organization_id', true), '')::uuid);

COMMIT;
