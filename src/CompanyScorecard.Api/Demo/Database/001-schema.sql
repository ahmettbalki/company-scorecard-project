CREATE TABLE organizations (
    id uuid PRIMARY KEY,
    currency_code char(3) NOT NULL
);

CREATE TABLE monthly_targets (
    organization_id uuid NOT NULL REFERENCES organizations(id),
    month date NOT NULL CHECK (EXTRACT(DAY FROM month) = 1),
    amount numeric(19,4) NOT NULL CHECK (amount >= 0),
    PRIMARY KEY (organization_id, month)
);

CREATE TABLE revenue_lines (
    organization_id uuid NOT NULL REFERENCES organizations(id),
    id uuid NOT NULL,
    month date NOT NULL CHECK (EXTRACT(DAY FROM month) = 1),
    planned_amount numeric(19,4) NOT NULL CHECK (planned_amount > 0),
    PRIMARY KEY (organization_id, id)
);

CREATE TABLE collections (
    organization_id uuid NOT NULL,
    id uuid NOT NULL,
    revenue_line_id uuid NOT NULL,
    paid_on date NOT NULL,
    amount numeric(19,4) NOT NULL CHECK (amount > 0),
    PRIMARY KEY (organization_id, id),
    FOREIGN KEY (organization_id, revenue_line_id) REFERENCES revenue_lines (organization_id, id)
);

CREATE INDEX collections_organization_payment_date ON collections (organization_id, paid_on);

CREATE ROLE scorecard_reader LOGIN NOSUPERUSER NOBYPASSRLS;
DO $$
BEGIN
    EXECUTE format('ALTER ROLE scorecard_reader PASSWORD %L', current_setting('scorecard.reader_password'));
END
$$;

GRANT SELECT ON organizations, monthly_targets, collections TO scorecard_reader;
ALTER TABLE organizations ENABLE ROW LEVEL SECURITY;
ALTER TABLE monthly_targets ENABLE ROW LEVEL SECURITY;
ALTER TABLE collections ENABLE ROW LEVEL SECURITY;
CREATE POLICY organizations_by_tenant ON organizations FOR SELECT TO scorecard_reader
    USING (id = NULLIF(current_setting('scorecard.organization_id', true), '')::uuid);
CREATE POLICY targets_by_tenant ON monthly_targets FOR SELECT TO scorecard_reader
    USING (organization_id = NULLIF(current_setting('scorecard.organization_id', true), '')::uuid);
CREATE POLICY collections_by_tenant ON collections FOR SELECT TO scorecard_reader
    USING (organization_id = NULLIF(current_setting('scorecard.organization_id', true), '')::uuid);
