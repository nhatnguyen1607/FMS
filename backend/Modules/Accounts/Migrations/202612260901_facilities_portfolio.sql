ALTER TABLE assignments
    DROP CONSTRAINT assignments_portfolio_check,
    ADD CONSTRAINT assignments_portfolio_check CHECK (portfolio IN ('training', 'research', 'facilities'));
