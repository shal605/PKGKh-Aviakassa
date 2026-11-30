-- Скрипт создания БД «Авиакасса» (СПб ГБПОУ «ПКГХ»)
-- СУБД: PostgreSQL 14+

CREATE TABLE users (
    user_id SERIAL PRIMARY KEY,
    login VARCHAR(50) UNIQUE NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    full_name VARCHAR(150) NOT NULL,
    role VARCHAR(20) NOT NULL CHECK (role IN ('operator', 'admin'))
);

CREATE TABLE airplanes (
    airplane_id SERIAL PRIMARY KEY,
    model VARCHAR(100) NOT NULL,
    seats_economy INT NOT NULL CHECK (seats_economy >= 0),
    seats_business INT NOT NULL CHECK (seats_business >= 0)
);

CREATE TABLE flights (
    flight_id SERIAL PRIMARY KEY,
    flight_number VARCHAR(20) NOT NULL,
    airplane_id INT REFERENCES airplanes(airplane_id) ON DELETE RESTRICT,
    departure_city VARCHAR(100) NOT NULL,
    arrival_city VARCHAR(100) NOT NULL,
    departure_date DATE NOT NULL,
    departure_time TIME NOT NULL
);

CREATE TABLE available_seats (
    seat_id SERIAL PRIMARY KEY,
    flight_id INT REFERENCES flights(flight_id) ON DELETE CASCADE,
    service_class VARCHAR(20) NOT NULL CHECK (service_class IN ('Эконом', 'Бизнес')),
    remaining_seats INT NOT NULL CHECK (remaining_seats >= 0),
    UNIQUE(flight_id, service_class)
);

CREATE TABLE prices (
    price_id SERIAL PRIMARY KEY,
    flight_id INT REFERENCES flights(flight_id) ON DELETE CASCADE,
    service_class VARCHAR(20) NOT NULL CHECK (service_class IN ('Эконом', 'Бизнес')),
    base_price DECIMAL(10, 2) NOT NULL CHECK (base_price > 0),
    UNIQUE(flight_id, service_class)
);

CREATE TABLE bookings (
    booking_id SERIAL PRIMARY KEY,
    booking_code VARCHAR(20) UNIQUE NOT NULL,
    flight_id INT REFERENCES flights(flight_id) ON DELETE RESTRICT,
    operator_id INT REFERENCES users(user_id) ON DELETE RESTRICT,
    service_class VARCHAR(20) NOT NULL,
    tickets_count INT NOT NULL CHECK (tickets_count > 0),
    total_cost DECIMAL(10, 2) NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

-- Тестовые учетные записи
INSERT INTO users (login, password_hash, full_name, role) VALUES
('operator1', '12345', 'Иванова Мария Петровна', 'operator'),
('admin', 'admin123', 'Смирнов Алексей Викторович', 'admin');

-- Тестовые воздушные суда
INSERT INTO airplanes (model, seats_economy, seats_business) VALUES
('Airbus A320', 150, 12),
('Boeing 737-800', 160, 16),
('Sukhoi Superjet 100', 87, 12);

-- Тестовые рейсы
INSERT INTO flights (flight_number, airplane_id, departure_city, arrival_city, departure_date, departure_time) VALUES
('SU-102', 1, 'Санкт-Петербург', 'Москва', CURRENT_DATE + INTERVAL '1 day', '10:30:00'),
('DP-405', 2, 'Санкт-Петербург', 'Сочи', CURRENT_DATE + INTERVAL '2 days', '14:15:00'),
('FV-612', 3, 'Москва', 'Казань', CURRENT_DATE + INTERVAL '1 day', '18:00:00');

-- Свободные места и тарифы
INSERT INTO available_seats (flight_id, service_class, remaining_seats) VALUES
(1, 'Эконом', 45), (1, 'Бизнес', 4),
(2, 'Эконом', 12), (2, 'Бизнес', 2),
(3, 'Эконом', 30), (3, 'Бизнес', 6);

INSERT INTO prices (flight_id, service_class, base_price) VALUES
(1, 'Эконом', 5500.00), (1, 'Бизнес', 14000.00),
(2, 'Эконом', 8900.00), (2, 'Бизнес', 21000.00),
(3, 'Эконом', 4800.00), (3, 'Бизнес', 12500.00);
