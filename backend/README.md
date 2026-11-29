# EdTech API - Testing Guide

Sample requests for trying the API by hand. Addresses are for a local `dotnet run` (`http://localhost:5157`). Every error body is ProblemDetails (`application/problem+json`): the message is in `detail` (domain exceptions mapped by `ExceptionMiddleware`, controller `BadRequest("...")` results through `ProblemDetailsResultFilter`), validation errors in `errors` (`{ "Field": ["..."] }`). The API's messages are in Turkish; the frontend translates them (`frontend/src/lib/errorTranslator.ts`).

The admin lists `/api/students`, `/api/enrollments`, `/api/teacherapplications` and `/api/supportrequests` always page: `page` (from 1, default 1) and `pageSize` (default 20, at most 100), plus a `q` search (students: name, number, e-mail; enrollments: course title, and student name or number where the caller may see them; applications: name, username, e-mail; support: name, e-mail, message) and their own filters (`courseId` on enrollments, `resolved` on support requests). `/api/courses` and `/api/teachers` page only when asked; without the parameters the whole list comes back (the catalogue searches it in the browser). The body is a plain array; the `X-Total-Count` header holds the number of rows before paging.

## 1. Authentication

### Requesting a sign-up code

Public sign-up opens only student accounts and first asks for the 8-character code sent by e-mail. In Development, when SMTP is not configured, no e-mail is sent: the API log shows a "Simulated e-mail to ..." entry with the code.

- **Endpoint:** `POST /api/auth/send-verification-email`

```json
{ "email": "ahmet@example.com" }
```

### Sign-up

- **Endpoint:** `POST /api/auth/register`

```json
{
  "firstName": "Ahmet",
  "lastName": "Yılmaz",
  "username": "ahmet",
  "email": "ahmet@example.com",
  "password": "at-least-8-chars",
  "verificationCode": "ABCDEFGH"
}
```

To apply as a teacher, add `"applyAsTeacher": true`, `"categoryIds"` (the branches, from `GET /api/categories`) and `"aboutMe"` to the same body; the account opens as a student and the application waits for an admin. Only an admin can open a teacher or admin account: `POST /api/auth/admin-create` (`role`: `User`, `Teacher` or `Admin`).

### Login and token

- **Endpoint:** `POST /api/auth/login`

```json
{ "username": "ahmet", "password": "at-least-8-chars" }
```

The response is `{ "token": "..." }`. Protected endpoints take an `Authorization: Bearer <token>` header. A wrong password returns `401` ("Geçersiz kullanıcı adı veya şifre.", invalid username or password); repeated failed attempts return `429`.

## 2. Courses

Adding a course needs an admin or a teacher.

- **Endpoint:** `POST /api/courses`

```json
{
  "title": "C# ile Backend Geliştirme",
  "categoryId": 1,
  "maxCapacity": 30,
  "price": 499
}
```

Validation error (`400`): empty title, no category, `maxCapacity` of 0 or less, negative `price`.

```json
{ "title": "", "categoryId": 0, "maxCapacity": 0, "price": -1 }
```

## 3. Students

Only an admin can add, edit and delete students.

- **Endpoint:** `POST /api/students`

```json
{
  "firstName": "Ahmet",
  "lastName": "Yılmaz",
  "studentNumber": "123456789"
}
```

A student number that is not exactly 9 digits (`"1234"`) returns `400`: "Öğrenci numarası tam 9 haneli olmalıdır." (the number must be exactly 9 digits). A number already used, also by a deleted student, returns `400` as well.

## 4. Enrollments

A student joins with their own account: `POST /api/enrollments/join/{courseId}` (for a paid course, first `POST /api/wallet/purchase/{courseId}`). An admin can enroll a student directly:

- **Endpoint:** `POST /api/enrollments/student/{studentId}/course/{courseId}` (no body)

A success returns `{ "message": "Öğrenci kursa başarıyla kaydedildi!" }`. Errors return ProblemDetails with the message in `detail`:

- Enrolling the same student in the same course twice: `409`, `Öğrenci bu kursa zaten kayıtlı.`
- A student that does not exist (e.g. `9999`): `404`, `Öğrenci bulunamadı.`
- A course that does not exist: `404`, `Kurs bulunamadı.`
