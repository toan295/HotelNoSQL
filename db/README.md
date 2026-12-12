# Hạ tầng NoSQL – HotelNoSQL

| DB | Vai trò | Cổng | Khởi tạo |
|---|---|---|---|
| MongoDB 7 | Hồ sơ loại phòng, đánh giá, FAQ, nhật ký ca, danh sách đoàn | 27017 | `db/mongodb/*.js` (tự chạy lần đầu) |
| Redis 7 | Giữ phòng TTL, cache tồn phòng, khóa đăng nhập, OTP, xếp hạng | 6379 | `db/redis/redis.conf` |
| Cassandra 4.1 | Nhật ký thao tác, lịch sử phòng, log lưu trú/tìm kiếm | 9042 | `db/cassandra/schema.cql` (service `cassandra-init`) |
| Elasticsearch 8 | Tìm kiếm tiếng Việt không dấu, gợi ý | 9200 | `db/elasticsearch/init.sh` (service `elasticsearch-init`) |

## Chạy
```powershell
.\start-infra.ps1          # lần đầu tạo .env từ .env.example
.\start-infra.ps1 -Down    # dừng
.\start-infra.ps1 -Reset   # xóa sạch dữ liệu để khởi tạo lại
```
Nạp dữ liệu mẫu Redis (tùy chọn): `docker compose exec -T redis redis-cli -a Hotel@Redis2026 < db/redis/seed.redis`

Yêu cầu: Docker Desktop, tối thiểu ~3 GB RAM trống. Mọi cổng chỉ mở trên 127.0.0.1.
SQL Server vẫn dùng LocalDB như cũ; nếu muốn chạy bằng Docker: `docker compose --profile sqlserver up -d`.
