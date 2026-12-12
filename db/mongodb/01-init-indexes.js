// Tạo collection + chỉ mục cho database hotel_nosql (xem SDS mục 5.2.3)
const d = db.getSiblingDB('hotel_nosql');
['room_type_profiles', 'reviews', 'faqs', 'shift_logs', 'group_manifests'].forEach(c => {
  if (!d.getCollectionNames().includes(c)) d.createCollection(c);
});
d.room_type_profiles.createIndex({ roomTypeId: 1 }, { unique: true });
d.reviews.createIndex({ bookingRoomId: 1 }, { unique: true });            // mỗi lượt ở một đánh giá
d.reviews.createIndex({ roomTypeId: 1, status: 1, createdAt: -1 });
d.reviews.createIndex({ rating: 1 });
d.faqs.createIndex({ question: 'text', keywords: 'text' }, { default_language: 'none' });
d.shift_logs.createIndex({ date: 1, shift: 1 });
d.group_manifests.createIndex({ bookingId: 1 }, { unique: true });
print('hotel_nosql: indexes OK');
