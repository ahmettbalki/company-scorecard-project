INSERT INTO organizations (id, currency_code, name, time_zone)
VALUES ('00000000-0000-4000-8000-000000000001', 'TRY', 'Örnek Kurum', 'Europe/Istanbul');

INSERT INTO monthly_targets (organization_id, month, amount)
VALUES ('00000000-0000-4000-8000-000000000001', '2026-12-01', 100000);

INSERT INTO revenue_lines (organization_id, id, month, planned_amount)
VALUES ('00000000-0000-4000-8000-000000000001', '00000000-0000-4000-8000-000000000011', '2026-12-01', 50000);

INSERT INTO collections (organization_id, id, revenue_line_id, paid_on, amount)
VALUES ('00000000-0000-4000-8000-000000000001', '00000000-0000-4000-8000-000000000021',
        '00000000-0000-4000-8000-000000000011', '2026-12-15', 25000);
