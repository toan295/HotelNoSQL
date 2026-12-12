// Dữ liệu mẫu. roomTypeId trùng MaLoai trong SQL Server (LP01..LP04). Chạy lại nhiều lần không trùng (upsert).
const d = db.getSiblingDB('hotel_nosql');
const now = new Date();

const profiles = [
  { roomTypeId: 'LP01', name: 'Standard', description: { vi: 'Phòng tiêu chuẩn gọn gàng, đầy đủ tiện nghi cơ bản.', en: 'Compact standard room with essential amenities.' },
    amenities: ['wifi', 'điều hòa', 'tv', 'tủ lạnh mini'], attributes: { view: 'nội khu', areaM2: 22, bedType: '1 giường đôi', balcony: false }, policies: { checkIn: '14:00', checkOut: '12:00', extraGuestFee: 200000 } },
  { roomTypeId: 'LP02', name: 'Superior', description: { vi: 'Phòng cao cấp có ban công hướng vườn, yên tĩnh.', en: 'Garden-view room with a balcony.' },
    amenities: ['wifi', 'điều hòa', 'tv', 'tủ lạnh mini', 'ban công'], attributes: { view: 'vườn', areaM2: 26, bedType: '1 giường đôi', balcony: true }, policies: { checkIn: '14:00', checkOut: '12:00', extraGuestFee: 200000 } },
  { roomTypeId: 'LP03', name: 'Deluxe', description: { vi: 'Phòng hạng sang giường king, có bồn tắm và ban công.', en: 'Deluxe king room with bathtub and balcony.' },
    amenities: ['wifi', 'điều hòa', 'tv', 'tủ lạnh mini', 'ban công', 'bồn tắm'], attributes: { view: 'thành phố', areaM2: 32, bedType: '1 giường king', balcony: true, bathtub: true }, policies: { checkIn: '14:00', checkOut: '12:00', extraGuestFee: 200000 } },
  { roomTypeId: 'LP04', name: 'Triple', description: { vi: 'Phòng ba người phù hợp gia đình nhỏ.', en: 'Triple room for small families.' },
    amenities: ['wifi', 'điều hòa', 'tv', 'tủ lạnh mini'], attributes: { view: 'nội khu', areaM2: 30, bedType: '1 giường đôi + 1 giường đơn', balcony: false, bedrooms: 1 }, policies: { checkIn: '14:00', checkOut: '12:00', extraGuestFee: 200000 } },
];
profiles.forEach(p => d.room_type_profiles.updateOne({ roomTypeId: p.roomTypeId }, { $set: { ...p, images: [], updatedAt: now } }, { upsert: true }));

const faqs = [
  ['chinh-sach', 'Khách sạn có chính sách hủy phòng như thế nào?', 'Hủy trước 30 ngày được hoàn cọc; hủy muộn hơn không hoàn cọc.', ['hủy phòng', 'hoàn cọc', 'chính sách hủy']],
  ['chinh-sach', 'Giờ nhận phòng và trả phòng là mấy giờ?', 'Nhận phòng từ 14:00, trả phòng trước 12:00.', ['nhận phòng', 'trả phòng', 'giờ check in', 'giờ check out']],
  ['thanh-toan', 'Đặt cọc bao nhiêu và thanh toán thế nào?', 'Đặt cọc 50% tổng tiền phòng bằng chuyển khoản; số còn lại thanh toán khi trả phòng.', ['đặt cọc', 'thanh toán', 'chuyển khoản']],
  ['dich-vu', 'Khách sạn có phục vụ ăn sáng không?', 'Có, bữa sáng buffet phục vụ từ 06:30 đến 09:30 tại nhà hàng tầng trệt.', ['ăn sáng', 'buffet', 'bữa sáng']],
  ['dich-vu', 'Có dịch vụ đưa đón sân bay không?', 'Có, vui lòng đặt trước 24 giờ qua lễ tân hoặc hotline.', ['đưa đón', 'sân bay', 'xe đưa đón']],
  ['phong', 'Phòng nào có ban công và bồn tắm?', 'Phòng Superior có ban công; phòng Deluxe có cả ban công và bồn tắm.', ['ban công', 'bồn tắm', 'deluxe', 'superior']],
  ['vi-tri', 'Khách sạn nằm ở đâu?', 'Khách sạn tọa lạc tại trung tâm TP. Đà Lạt, Lâm Đồng, thuận tiện di chuyển.', ['địa chỉ', 'ở đâu', 'vị trí', 'liên hệ']],
  ['chinh-sach', 'Có cho mang thú cưng không?', 'Hiện khách sạn chưa nhận thú cưng.', ['thú cưng', 'chó', 'mèo']],
];
faqs.forEach(([category, question, answer, keywords]) =>
  d.faqs.updateOne({ question }, { $set: { category, question, answer, keywords, isActive: true } }, { upsert: true }));

// Đánh giá mẫu (bookingRoomId dạng SEED-xxxx, đánh dấu isSeed để dễ xóa)
const comments = ['Phòng sạch sẽ, nhân viên thân thiện.', 'Vị trí thuận tiện, hơi ồn buổi tối.', 'Giá hợp lý, sẽ quay lại.', 'Giường êm, bữa sáng ngon.', 'Phòng hơi nhỏ nhưng đầy đủ tiện nghi.'];
const types = ['LP01', 'LP02', 'LP03', 'LP04'];
for (let i = 1; i <= 40; i++) {
  const rating = 3 + (i % 3);
  d.reviews.updateOne({ bookingRoomId: 'SEED-' + String(i).padStart(4, '0') }, { $setOnInsert: {
    bookingRoomId: 'SEED-' + String(i).padStart(4, '0'), roomTypeId: types[i % 4], guestId: 'SEED', guestName: 'Khách mẫu ' + i,
    rating, criteria: { cleanliness: Math.min(5, rating + 1), location: rating, service: rating, value: Math.max(1, rating - 1) },
    comment: comments[i % comments.length], images: [], status: 'visible', isSeed: true,
    createdAt: new Date(now.getTime() - i * 86400000) } }, { upsert: true });
}
print('hotel_nosql seed OK: profiles=' + d.room_type_profiles.countDocuments() + ' faqs=' + d.faqs.countDocuments() + ' reviews=' + d.reviews.countDocuments());
