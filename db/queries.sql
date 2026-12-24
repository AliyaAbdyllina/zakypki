-- 1. Фильтрация: только новые заявки.
SELECT number, title, status
FROM purchase_requests
WHERE status = 'New';

-- 2. Сортировка: сначала самые недавно созданные заявки.
SELECT number, status, created_at
FROM purchase_requests
ORDER BY created_at DESC, id DESC;

-- 3. JOIN: материал, код статуса и роль создателя из связанных таблиц.
SELECT
    pr.number,
    m.name AS material_name,
    s.code AS status,
    r.code AS creator_role
FROM purchase_requests AS pr
JOIN materials AS m ON m.id = pr.material_id
JOIN statuses AS s ON s.code = pr.status
JOIN users AS u ON u.id = pr.created_by_user_id
JOIN roles AS r ON r.code = u.role
ORDER BY pr.id;

-- 4. GROUP BY: все допустимые статусы, включая статусы без заявок.
SELECT s.code AS status, COUNT(pr.id) AS request_count
FROM statuses AS s
LEFT JOIN purchase_requests AS pr ON pr.status = s.code
GROUP BY s.code
ORDER BY s.code;

-- Отрицательные проверки FK, CHECK и других ограничений — в checks.sql.
-- Этот файл выполняет только SELECT и должен завершаться без ошибок.
