START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261127180003_SupportDtek18Groups') THEN
    ALTER TABLE schedule_history ALTER COLUMN group_name TYPE character varying(20);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261127180003_SupportDtek18Groups') THEN
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30171, 301, 7, '7.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30172, 301, 7, '7.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30181, 301, 8, '8.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30182, 301, 8, '8.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30191, 301, 9, '9.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30192, 301, 9, '9.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30201, 301, 10, '10.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30202, 301, 10, '10.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30211, 301, 11, '11.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30212, 301, 11, '11.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30221, 301, 12, '12.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30222, 301, 12, '12.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30231, 301, 13, '13.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30232, 301, 13, '13.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30241, 301, 14, '14.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30242, 301, 14, '14.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30251, 301, 15, '15.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30252, 301, 15, '15.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30261, 301, 16, '16.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30262, 301, 16, '16.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30271, 301, 17, '17.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30272, 301, 17, '17.2', 2);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30281, 301, 18, '18.1', 1);
    INSERT INTO outage_groups (id, dso_id, group_no, name, subgroup)
    VALUES (30282, 301, 18, '18.2', 2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261127180003_SupportDtek18Groups') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261127180003_SupportDtek18Groups', '10.0.15');
    END IF;
END $EF$;
COMMIT;

