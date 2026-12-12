-- Keyspace hotel_log – nhật ký dạng họ cột (xem SDS mục 5.4)
-- Id dùng kiểu text vì ứng dụng dùng mã chuỗi (TenDN, MaPhong 'P101', MaLoai 'LP01'...)
CREATE KEYSPACE IF NOT EXISTS hotel_log
  WITH replication = {'class': 'SimpleStrategy', 'replication_factor': 1};
USE hotel_log;

CREATE TABLE IF NOT EXISTS audit_by_user (
  user_id text, month text,              -- month dạng '2026-11'
  event_time timestamp, event_id timeuuid,
  action_type text, entity_type text, entity_id text,
  result text, error_code text, detail text, ip text,
  PRIMARY KEY ((user_id, month), event_time, event_id)
) WITH CLUSTERING ORDER BY (event_time DESC, event_id DESC);

CREATE TABLE IF NOT EXISTS audit_by_action (
  action_type text, day date,
  event_time timestamp, event_id timeuuid,
  user_id text, entity_type text, entity_id text,
  result text, error_code text, detail text, ip text,
  PRIMARY KEY ((action_type, day), event_time, event_id)
) WITH CLUSTERING ORDER BY (event_time DESC, event_id DESC);

CREATE TABLE IF NOT EXISTS room_status_history (
  room_id text, month text, changed_at timestamp,
  old_status text, new_status text, changed_by text, note text,
  PRIMARY KEY ((room_id, month), changed_at)
) WITH CLUSTERING ORDER BY (changed_at DESC);

CREATE TABLE IF NOT EXISTS stay_log_by_day (
  checkin_date date, checkin_time timestamp, booking_room_id text,
  full_name text, id_type text, id_number text, nationality text,
  room_no text, expected_checkout date,
  PRIMARY KEY ((checkin_date), checkin_time, booking_room_id)
) WITH default_time_to_live = 126144000;     -- ~4 năm, đáp ứng lưu tối thiểu 36 tháng

CREATE TABLE IF NOT EXISTS search_log_by_day (
  day date, searched_at timestamp, search_id uuid,
  keyword text, checkin date, checkout date, guests int, result_count int,
  PRIMARY KEY ((day), searched_at, search_id)
) WITH CLUSTERING ORDER BY (searched_at DESC, search_id ASC)
  AND default_time_to_live = 7776000;        -- 90 ngày
