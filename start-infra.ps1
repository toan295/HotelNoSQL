# Khởi động hạ tầng NoSQL (MongoDB, Redis, Cassandra, Elasticsearch) bằng Docker Desktop.
# Dùng:  .\start-infra.ps1            (chạy)   |  .\start-infra.ps1 -Down   (dừng)   |  -Reset (xóa sạch dữ liệu)
param([switch]$Down, [switch]$Reset)
Set-Location $PSScriptRoot
if (-not (Test-Path .env)) { Copy-Item .env.example .env; Write-Host "Đã tạo .env từ .env.example" }
if ($Reset) { docker compose down -v; exit }
if ($Down)  { docker compose down; exit }
docker compose up -d
Write-Host "Đang chờ các dịch vụ sẵn sàng (Cassandra mất ~1-2 phút)..."
docker compose ps
Write-Host "`nKiểm tra nhanh:"
Write-Host "  MongoDB : docker compose exec mongodb mongosh -u hotel_admin -p Hotel@Mongo2026 --authenticationDatabase admin hotel_nosql --eval 'db.getCollectionNames()'"
Write-Host "  Redis   : docker compose exec redis redis-cli -a Hotel@Redis2026 ping"
Write-Host "  Cassandra: docker compose exec cassandra cqlsh -e 'DESCRIBE KEYSPACES'"
Write-Host "  Elastic : curl http://localhost:9200/_cat/indices?v"
