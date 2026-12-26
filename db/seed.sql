-- Локальные тестовые данные ЛР9. Это учебные записи, не реальные учётные данные.
-- password_hash содержит корректные хэши ASP.NET Core Identity PasswordHasher.
-- Для них сгенерированы отдельные случайные учебные пароли, не сохраняемые в Git.
-- Это не пароли действующих пользователей; локальные пароли задаются отдельно.
-- Пользователи и материалы используют ID из тестового набора ЛР8.

BEGIN;

INSERT INTO roles (code) VALUES
    ('SupplyEmployee'),
    ('PurchasingSpecialist'),
    ('SupplyManager');

INSERT INTO statuses (code) VALUES
    ('New'),
    ('InProgress'),
    ('Closed'),
    ('Cancelled');

INSERT INTO users (id, login, full_name, password_hash, role) VALUES
    (1, 'supply.employee', 'Сотрудник отдела снабжения', 'AQAAAAIAAYagAAAAEMHPNWRbhgdXeeM5DEfC60ku4FU8N1C56ACsX1JWYVwsaMXSvHUkPRat/2y4DnwTjw==', 'SupplyEmployee'),
    (2, 'supply.manager', 'Руководитель отдела снабжения', 'AQAAAAIAAYagAAAAEBq3+y4zq8xjwQe5k6PqgR7fb3tjtvfzHD8IGBpt1rOVCnaqTR27qTtIfiNmQ1BSJg==', 'SupplyManager'),
    (5, 'purchasing.specialist.1', 'Специалист по закупкам 1', 'AQAAAAIAAYagAAAAEBl7kOCYJwi90Nb3WAirdkaAk4h8OyMAolqFuX2rDu+/lZrAjK8rLw6ZFLutv93sig==', 'PurchasingSpecialist'),
    (6, 'purchasing.specialist.2', 'Специалист по закупкам 2', 'AQAAAAIAAYagAAAAEMXPxYlCZ52Hwncha5Q1F5+vJFwlLo3eVG+qXx+yIgcDZpI9V6v2jC4ScCkcFWSC2g==', 'PurchasingSpecialist');

INSERT INTO materials (id, name) VALUES
    (1, 'Лист стальной'),
    (2, 'Лист алюминиевый');

INSERT INTO purchase_requests
    (id, number, title, description, material_id, status, created_at, created_by_user_id, assignee_user_id)
VALUES
    (1, 'ЗК-1', 'Закупка стального листа', 'Стальной лист для учебной демонстрации закупки.', 1, 'New',        TIMESTAMPTZ '2026-12-01 09:00:00+03', 1, NULL),
    (2, 'ЗК-2', 'Закупка алюминиевого листа', 'Алюминиевый лист передан специалисту в работу.', 2, 'InProgress', TIMESTAMPTZ '2026-12-02 10:30:00+03', 1, 5),
    (3, 'ЗК-3', 'Закупка листового материала', 'Заявка на листовой материал успешно завершена.', 1, 'Closed',     TIMESTAMPTZ '2026-12-03 11:15:00+03', 1, 5),
    (4, 'ЗК-4', 'Отмена закупки материала', 'Потребность в листовом материале больше отсутствует.', 2, 'Cancelled', TIMESTAMPTZ '2026-12-04 12:45:00+03', 1, 6);

-- Синхронизируем identity-последовательности после явных учебных ID.
SELECT setval(pg_get_serial_sequence('users', 'id'), (SELECT max(id) FROM users));
SELECT setval(pg_get_serial_sequence('materials', 'id'), (SELECT max(id) FROM materials));
SELECT setval(pg_get_serial_sequence('purchase_requests', 'id'), (SELECT max(id) FROM purchase_requests));

COMMIT;
