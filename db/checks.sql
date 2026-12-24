-- Проверки ЛР9 после schema.sql и seed.sql в отдельной тестовой базе.
-- Ожидаемые ошибки перехватываются с проверкой SQLSTATE.
-- Все изменения строк и временные функции откатываются в конце.
BEGIN;

DO $$
BEGIN
    IF current_database() !~ '^zakypki_lr09_test_[a-z0-9_]+$' THEN
        RAISE EXCEPTION 'Для checks.sql нужна отдельная база zakypki_lr09_test_<суффикс>';
    END IF;
END;
$$;

CREATE FUNCTION pg_temp.assert_true(label varchar, condition boolean)
RETURNS void LANGUAGE plpgsql AS $$
BEGIN
    IF condition IS DISTINCT FROM TRUE THEN
        RAISE EXCEPTION 'FAIL: %', label;
    END IF;
    RAISE NOTICE 'PASS: %', label;
END;
$$;

CREATE FUNCTION pg_temp.expect_error(label varchar, statement varchar, expected_state varchar)
RETURNS void LANGUAGE plpgsql AS $$
DECLARE
    actual_state varchar(5);
BEGIN
    BEGIN
        EXECUTE statement;
        RAISE EXCEPTION 'FAIL: %: statement unexpectedly succeeded', label;
    EXCEPTION WHEN OTHERS THEN
        GET STACKED DIAGNOSTICS actual_state = RETURNED_SQLSTATE;
        IF actual_state <> expected_state THEN
            RAISE EXCEPTION 'FAIL: %: SQLSTATE %, expected %', label, actual_state, expected_state;
        END IF;
        RAISE NOTICE 'PASS: % (SQLSTATE %)', label, actual_state;
    END;
END;
$$;

-- Набор seed, PK, FK, UNIQUE и обязательность всех колонок.
SELECT pg_temp.assert_true('seed counts',
    (SELECT count(*) = 3 FROM roles)
    AND (SELECT count(*) = 4 FROM statuses)
    AND (SELECT count(*) = 4 FROM users)
    AND (SELECT count(*) = 2 FROM materials)
    AND (SELECT count(*) = 4 FROM purchase_requests));

DO $$
DECLARE
    item record;
    expected_nullable varchar(3);
BEGIN
    FOR item IN
        SELECT table_name, column_name, is_nullable
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name IN ('roles', 'statuses', 'users', 'materials', 'purchase_requests')
    LOOP
        expected_nullable := CASE
            WHEN item.table_name = 'purchase_requests' AND item.column_name = 'assignee_user_id'
            THEN 'YES' ELSE 'NO' END;
        PERFORM pg_temp.assert_true('nullable ' || item.table_name || '.' || item.column_name,
            item.is_nullable = expected_nullable);
    END LOOP;

    FOR item IN SELECT * FROM (VALUES
        ('roles', 'code', 20), ('statuses', 'code', 10),
        ('users', 'login', 256), ('users', 'full_name', 256),
        ('users', 'password_hash', 1024), ('users', 'role', 20),
        ('materials', 'name', 256), ('purchase_requests', 'number', 13),
        ('purchase_requests', 'title', 80), ('purchase_requests', 'description', 500),
        ('purchase_requests', 'status', 10)
    ) AS expected(table_name, column_name, max_length)
    LOOP
        PERFORM pg_temp.assert_true('varchar ' || item.table_name || '.' || item.column_name,
            (SELECT data_type = 'character varying' AND character_maximum_length = item.max_length
             FROM information_schema.columns
             WHERE table_schema = 'public' AND table_name = item.table_name
               AND column_name = item.column_name));
        PERFORM pg_temp.expect_error('length ' || item.table_name || '.' || item.column_name,
            format('UPDATE %I SET %I = repeat(''x'', %s)',
                item.table_name, item.column_name, item.max_length + 1), '22001');
    END LOOP;
END;
$$;

SELECT pg_temp.assert_true('five primary keys',
    (SELECT count(*) = 5 FROM information_schema.table_constraints
     WHERE table_schema = 'public' AND constraint_type = 'PRIMARY KEY'));
SELECT pg_temp.assert_true('five foreign keys',
    (SELECT count(*) = 5 FROM information_schema.table_constraints
     WHERE table_schema = 'public' AND constraint_type = 'FOREIGN KEY'));
SELECT pg_temp.assert_true('three unique constraints',
    (SELECT count(*) = 3 FROM information_schema.table_constraints
     WHERE table_schema = 'public' AND constraint_type = 'UNIQUE'));
SELECT pg_temp.assert_true('status index',
    (SELECT count(*) = 1 FROM pg_indexes WHERE schemaname = 'public'
     AND tablename = 'purchase_requests' AND indexname = 'purchase_requests_status_idx'
     AND indexdef LIKE '%(status)'));
SELECT pg_temp.assert_true('material index',
    (SELECT count(*) = 1 FROM pg_indexes WHERE schemaname = 'public'
     AND tablename = 'purchase_requests' AND indexname = 'purchase_requests_material_id_idx'
     AND indexdef LIKE '%(material_id)'));

-- Дубли первичных и уникальных ключей.
SELECT pg_temp.expect_error('roles PK',
    $$INSERT INTO roles(code) VALUES ('SupplyEmployee')$$, '23505');
SELECT pg_temp.expect_error('statuses PK',
    $$INSERT INTO statuses(code) VALUES ('New')$$, '23505');
SELECT pg_temp.expect_error('users PK',
    $$UPDATE users SET id = 1 WHERE id = 2$$, '23505');
SELECT pg_temp.expect_error('materials PK',
    $$UPDATE materials SET id = 1 WHERE id = 2$$, '23505');
SELECT pg_temp.expect_error('requests PK',
    $$UPDATE purchase_requests SET id = 1 WHERE id = 2$$, '23505');
SELECT pg_temp.expect_error('login UNIQUE',
    $$UPDATE users SET login = (SELECT login FROM users WHERE id = 1) WHERE id = 2$$, '23505');
SELECT pg_temp.expect_error('material name UNIQUE',
    $$UPDATE materials SET name = (SELECT name FROM materials WHERE id = 1) WHERE id = 2$$, '23505');
SELECT pg_temp.expect_error('request number UNIQUE',
    $$UPDATE purchase_requests SET number = (SELECT number FROM purchase_requests WHERE id = 1) WHERE id = 2$$, '23505');

-- Недопустимые коды: FK в основных таблицах, CHECK в справочниках.
SELECT pg_temp.expect_error('unknown user role FK',
    $$UPDATE users SET role = 'UnknownRole' WHERE id = 1$$, '23503');
SELECT pg_temp.expect_error('unknown request status FK',
    $$UPDATE purchase_requests SET status = 'Done' WHERE id = 1$$, '23503');
SELECT pg_temp.expect_error('unknown role dictionary CHECK',
    $$INSERT INTO roles(code) VALUES ('UnknownRole')$$, '23514');
SELECT pg_temp.expect_error('unknown status dictionary CHECK',
    $$INSERT INTO statuses(code) VALUES ('Done')$$, '23514');
SELECT pg_temp.expect_error('material FK',
    $$UPDATE purchase_requests SET material_id = 999 WHERE id = 1$$, '23503');
SELECT pg_temp.expect_error('creator FK',
    $$UPDATE purchase_requests SET created_by_user_id = 999 WHERE id = 1$$, '23503');
SELECT pg_temp.expect_error('assignee FK',
    $$UPDATE purchase_requests SET assignee_user_id = 999 WHERE id = 1$$, '23503');
SELECT pg_temp.expect_error('referenced role delete FK',
    $$DELETE FROM roles WHERE code = 'SupplyEmployee'$$, '23503');
SELECT pg_temp.expect_error('referenced status delete FK',
    $$DELETE FROM statuses WHERE code = 'New'$$, '23503');

-- Каждый NOT NULL проверяется фактическим UPDATE.
DO $$
DECLARE item record;
BEGIN
    FOR item IN
        SELECT table_name, column_name FROM information_schema.columns
        WHERE table_schema = 'public' AND is_nullable = 'NO'
          AND table_name IN ('roles', 'statuses', 'users', 'materials', 'purchase_requests')
    LOOP
        PERFORM pg_temp.expect_error('NOT NULL ' || item.table_name || '.' || item.column_name,
            format('UPDATE %I SET %I = NULL', item.table_name, item.column_name), '23502');
    END LOOP;
END;
$$;

-- Существующие CHECK обязательных строк и положительных внешних ID.
SELECT pg_temp.expect_error('blank login', $$UPDATE users SET login = ' ' WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('blank full name', $$UPDATE users SET full_name = ' ' WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('blank hash', $$UPDATE users SET password_hash = ' ' WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('blank material name', $$UPDATE materials SET name = ' ' WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('blank number', $$UPDATE purchase_requests SET number = ' ' WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('short title', $$UPDATE purchase_requests SET title = 'abcd' WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('blank title', $$UPDATE purchase_requests SET title = '     ' WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('short description', $$UPDATE purchase_requests SET description = '123456789' WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('blank description', $$UPDATE purchase_requests SET description = repeat(' ', 10) WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('nonpositive material id', $$UPDATE purchase_requests SET material_id = 0 WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('nonpositive creator id', $$UPDATE purchase_requests SET created_by_user_id = 0 WHERE id = 1$$, '23514');
SELECT pg_temp.expect_error('nonpositive assignee id', $$UPDATE purchase_requests SET assignee_user_id = 0 WHERE id = 1$$, '23514');

-- Проверка результатов четырёх обязательных запросов на исходном seed.
SELECT pg_temp.assert_true('filter New',
    (SELECT array_agg(id) = ARRAY[1] FROM purchase_requests WHERE status = 'New'));
SELECT pg_temp.assert_true('sort created_at DESC',
    (SELECT array_agg(id ORDER BY created_at DESC, id DESC) = ARRAY[4,3,2,1] FROM purchase_requests));
SELECT pg_temp.assert_true('JOIN all dictionaries',
    (SELECT count(*) = 4 FROM purchase_requests pr
     JOIN materials m ON m.id = pr.material_id
     JOIN statuses s ON s.code = pr.status
     JOIN users u ON u.id = pr.created_by_user_id
     JOIN roles r ON r.code = u.role));
SELECT pg_temp.assert_true('GROUP BY four statuses',
    (SELECT count(*) = 4 AND bool_and(request_count = 1) FROM
        (SELECT s.code, count(pr.id) AS request_count FROM statuses s
         LEFT JOIN purchase_requests pr ON pr.status = s.code GROUP BY s.code) counts));
SELECT pg_temp.assert_true('unassigned New allowed',
    (SELECT assignee_user_id IS NULL AND status = 'New' FROM purchase_requests WHERE id = 1));

-- Допустимые границы длины. Строки будут восстановлены ROLLBACK.
UPDATE users SET login = repeat('l', 256), full_name = repeat('n', 256),
    password_hash = repeat('h', 1024) WHERE id = 1;
UPDATE materials SET name = repeat('m', 256) WHERE id = 1;
UPDATE purchase_requests SET number = 'ЗК-2147483647', title = repeat('t', 80),
    description = repeat('d', 500) WHERE id = 1;
SELECT pg_temp.assert_true('maximum allowed lengths',
    (SELECT char_length(login) = 256 AND char_length(full_name) = 256
        AND char_length(password_hash) = 1024 FROM users WHERE id = 1)
    AND (SELECT char_length(name) = 256 FROM materials WHERE id = 1)
    AND (SELECT char_length(number) = 13 AND char_length(title) = 80
        AND char_length(description) = 500 FROM purchase_requests WHERE id = 1));
UPDATE purchase_requests SET title = '12345', description = '1234567890' WHERE id = 1;
SELECT pg_temp.assert_true('minimum allowed lengths',
    (SELECT char_length(title) = 5 AND char_length(description) = 10
     FROM purchase_requests WHERE id = 1));

ROLLBACK;
