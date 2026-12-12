CREATE ROLE scorecard_reader LOGIN NOSUPERUSER NOBYPASSRLS;
DO $$
BEGIN
    EXECUTE format('ALTER ROLE scorecard_reader PASSWORD %L', current_setting('scorecard.reader_password'));
END
$$;
