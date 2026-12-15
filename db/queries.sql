-- 1. Новые заявки, сначала самые недавно созданные.
SELECT number, title, status, created_at
FROM purchase_requests
WHERE status = 'New'
ORDER BY created_at DESC;

-- 2. Заявки вместе с названием материала из справочника.
SELECT
    pr.number,
    pr.title,
    m.name AS material_name,
    pr.status,
    pr.created_at
FROM purchase_requests AS pr
JOIN materials AS m ON m.id = pr.material_id
ORDER BY pr.created_at DESC;

-- 3. Количество заявок в каждом статусе.
SELECT status, COUNT(*) AS request_count
FROM purchase_requests
GROUP BY status
ORDER BY status;

-- 4. Отдельная отрицательная проверка CHECK.
-- Запустите этот INSERT отдельно после успешных SELECT выше.
-- Ожидается отказ с нарушением purchase_requests_status_check;
-- строка с недопустимым статусом Done не должна сохраниться.
-- Проверку запускайте только в отдельной учебной базе.
INSERT INTO purchase_requests
    (number, title, description, material_id, status, created_by_user_id)
VALUES
    ('CHECK-INVALID', 'Проверка ограничения статуса', 'Тестовая строка для проверки CHECK.', 1, 'Done', 1);
