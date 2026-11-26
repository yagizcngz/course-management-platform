# EdTech API - Test Rehberi

API'yi elle denerken kullanabileceğiniz örnek istekler. Adresler yerel `dotnet run` içindir (`http://localhost:5157`). Hata gövdeleri düz metindir (`ExceptionMiddleware` ve controller'ların `BadRequest("...")` dönüşleri); FluentValidation hataları ASP.NET'in `{ "errors": { "Alan": ["..."] } }` biçimindedir.

## 1. Kimlik doğrulama

### Kayıt kodu isteme

Herkese açık kayıt yalnızca öğrenci hesabı açar ve önce e-postaya gelen 8 karakterlik kodu ister. Development'ta SMTP ayarlanmamışsa e-posta gönderilmez, kod API konsoluna `[SIMULATED EMAIL]` satırıyla yazılır.

- **Adres:** `POST /api/auth/send-verification-email`

```json
{ "email": "ahmet@example.com" }
```

### Kayıt

- **Adres:** `POST /api/auth/register`

```json
{
  "firstName": "Ahmet",
  "lastName": "Yılmaz",
  "username": "ahmet",
  "email": "ahmet@example.com",
  "password": "en-az-8-karakter",
  "verificationCode": "ABCDEFGH"
}
```

Eğitmen başvurusu için aynı gövdeye `"applyAsTeacher": true`, `"branch"` ve `"aboutMe"` eklenir; hesap öğrenci olarak açılır, başvuru yönetici onayına gider. Eğitmen ya da yönetici hesabını yalnızca bir yönetici açar: `POST /api/auth/admin-create` (`role`: `User`, `Teacher` veya `Admin`).

### Giriş ve token

- **Adres:** `POST /api/auth/login`

```json
{ "username": "ahmet", "password": "en-az-8-karakter" }
```

Yanıt `{ "token": "..." }`. Korumalı uç noktalara `Authorization: Bearer <token>` başlığıyla gidilir. Yanlış parola `401` ("Geçersiz kullanıcı adı veya şifre."), art arda hatalı denemeler `429` döner.

## 2. Kurslar

Kurs eklemek yönetici veya eğitmen ister.

- **Adres:** `POST /api/courses`

```json
{
  "title": "C# ile Backend Geliştirme",
  "category": "Yazılım",
  "maxCapacity": 30,
  "price": 499
}
```

Doğrulama hatası (`400`): boş başlık, kategori seçilmemesi, `maxCapacity` 0 veya altı, negatif `price`.

```json
{ "title": "", "category": "", "maxCapacity": 0, "price": -1 }
```

## 3. Öğrenciler

Öğrenci eklemek, düzenlemek ve silmek yalnızca yönetici işidir.

- **Adres:** `POST /api/students`

```json
{
  "firstName": "Ahmet",
  "lastName": "Yılmaz",
  "studentNumber": "123456789"
}
```

Öğrenci numarası tam 9 haneli değilse (`"1234"`) `400` döner: "Öğrenci numarası tam 9 haneli olmalıdır."

## 4. Kayıtlar

Öğrenci kendi hesabıyla katılır: `POST /api/enrollments/join/{courseId}` (ücretli kursta önce `POST /api/wallet/purchase/{courseId}`). Yönetici bir öğrenciyi doğrudan kaydedebilir:

- **Adres:** `POST /api/enrollments/student/{studentId}/course/{courseId}` (gövde yok)

Başarılı yanıt `{ "message": "Öğrenci kursa başarıyla kaydedildi!" }`. Hatalar `400` ve düz metin döner:

- Aynı öğrenciyi aynı kursa ikinci kez kaydetmek: `Öğrenci bu kursa zaten kayıtlı.`
- Olmayan öğrenci (örn. `9999`): `Öğrenci bulunamadı.`
- Olmayan kurs: `Kurs bulunamadı.`
