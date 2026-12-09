# API Endpoints Reference

This document describes all server-side endpoints in ClubEventWeb. This is a traditional MVC application with Razor views, not a REST API. Endpoints return HTML views or perform server-side actions with redirects.

## Base URL
- Development: `http://localhost:5000` / `https://localhost:5001`
- Docker: `http://localhost:8080` / `https://localhost:8081`
- Production: `https://yourdomain.com`

## Authentication
All endpoints except public ones require authentication via ASP.NET Core Identity cookie authentication.

### Roles
- **Admin**: Full access to all features
- **CheckIn**: Event attendee management, QR check-in
- **Student**: Event registration, my events, community posts

---

## Public Endpoints (No Auth Required)

### Health Checks
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/health` | Liveness probe - returns "Healthy" |
| GET | `/health/ready` | Readiness probe - checks DB + Email config |

### QR Code Display
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/Events/QrCode/{token}` | Returns SVG QR code for check-in token |

### Account
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/Account/Login` | Login page |
| POST | `/Account/Login` | Process login |
| POST | `/Account/Logout` | Sign out |
| GET | `/Account/AccessDenied` | Access denied page |
| GET | `/Account/SetupAdmin` | Initial admin setup (only if no users exist) |
| POST | `/Account/SetupAdmin` | Create initial admin |

---

## Authenticated Endpoints

### Events (Admin, CheckIn)

#### Dashboard
| Method | Endpoint | Description | Query Params |
|--------|----------|-------------|--------------|
| GET | `/Events` | Event dashboard with stats | `search`, `from`, `to`, `status` |
| GET | `/Events/Calendar` | Monthly calendar view | `year`, `month` |

#### CRUD (Admin Only)
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/Events/Details/{id}` | Event details |
| GET | `/Events/Create` | Create event form |
| POST | `/Events/Create` | Create event |
| GET | `/Events/Edit/{id}` | Edit event form |
| POST | `/Events/Edit/{id}` | Update event |
| GET | `/Events/Delete/{id}` | Delete confirmation |
| POST | `/Events/Delete/{id}` | Delete event |

#### Attendee Management
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/Events/Attendees/{id}` | View attendees (sorted: cancelled → waitlisted → registered) |
| POST | `/Events/CheckIn` | Manual check-in by attendee ID |
| POST | `/Events/CheckInQr` | QR code check-in |
| GET | `/Events/ExportAttendees/{id}` | Download CSV export |
| POST | `/Events/CancelRegistration` | Cancel registration + promote waitlist |

#### Event Parameters
```
CheckIn: attendeeId (int), eventId (int)
CheckInQr: eventId (int), token (string)
CancelRegistration: attendeeId (int), eventId (int)
```

### Attendee (Student + Public Registration)

| Method | Endpoint | Description | Auth |
|--------|----------|-------------|------|
| GET | `/Attendee` | Browse active events | Public |
| GET | `/Attendee/MyEvents` | My registrations | Student |
| GET | `/Attendee/Register/{eventId}` | Registration form | Public |
| POST | `/Attendee/Register` | Submit registration | Public* |
| GET | `/Attendee/Success` | Success page with QR | Public |

*Students auto-filled email from identity; public users enter email manually.

#### Registration Form Data
```csharp
EventId (int, required)
FullName (string, required, max 100)
StudentId (string, required, max 20) - unique per event
Email (string, required, max 256) - auto-filled for students
```

#### Success Page
```
/Attendee/Success?id={attendeeId}&token={checkInToken}
```

### Account (Authenticated)

| Method | Endpoint | Description | Auth |
|--------|----------|-------------|------|
| GET | `/Account/ChangeInitialPassword` | Change password page | Required + MustChangePassword claim |
| POST | `/Account/ChangeInitialPassword` | Update password | Required + MustChangePassword claim |

### Admin (Admin Only)

#### Staff Management
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/Admin/Staff` | List check-in staff |
| POST | `/Admin/CreateStaff` | Create staff account |
| POST | `/Admin/RemoveStaff` | Remove staff role |

#### Student Management
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/Admin/Students` | List students |
| POST | `/Admin/CreateStudent` | Create student with temp password |
| POST | `/Admin/EditStudent` | Update student email |
| POST | `/Admin/DeleteStudent` | Delete student |

#### Staff Form Data
```csharp
NewStaff.Email (string, required, email)
NewStaff.Password (string, required, min 12)
NewStaff.ConfirmPassword (string, required)
```

#### Student Form Data
```csharp
// Create
NewStudent.Email (string, required, email)

// Edit
UserId (string, required)
Email (string, required, email)
```

### Community (Admin, CheckIn, Student)

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/Community` | Community board (paginated) |
| POST | `/Community/Create` | Create post |
| GET | `/Community/Edit/{id}` | Edit post form |
| POST | `/Community/Edit` | Update post |
| POST | `/Community/Delete` | Delete post |
| POST | `/Community/CreateComment` | Add comment |
| POST | `/Community/EditComment` | Edit comment |
| POST | `/Community/DeleteComment` | Delete comment |

#### Post Data
```csharp
// Create
NewPost.Title (string, required, max 160)
NewPost.Content (string, required, max 10000)

// Edit
Id (int, required)
Title (string, required, max 160)
Content (string, required, max 10000)
ReturnPage (int, default 1)
```

#### Comment Data
```csharp
// Create
postId (int, required)
Content (string, required, max 3000)

// Edit
id (int, required)
content (string, required, max 3000)
page (int, default 1)
```

### Profile (Authenticated)

| Method | Endpoint | Description | Auth |
|--------|----------|-------------|------|
| GET | `/Profile` | Member directory | Any |
| GET | `/Profile/Details/{id}` | View profile | Any |
| GET | `/Profile/Edit` | Edit own profile | Any |
| GET | `/Profile/Edit/{id}` | Edit any profile | Admin |
| POST | `/Profile/Edit` | Update profile | Any/Admin |

#### Profile Form Data
```csharp
UserId (string, required)
DisplayName (string, required, max 80)
Bio (string, optional, max 500)
Avatar (IFormFile, optional, max 2MB, JPG/PNG/WebP)
RemoveAvatar (bool)
ExistingAvatarUrl (string, hidden)
Role (string, hidden)
```

---

## HTTP Status Codes

| Code | Meaning |
|------|---------|
| 200 | Success (HTML view) |
| 302 | Redirect (after POST) |
| 400 | Bad Request (invalid params) |
| 403 | Forbidden (insufficient role) |
| 404 | Not Found |
| 500 | Server Error |

---

## Rate Limits

| Policy | Endpoints | Limit |
|--------|-----------|-------|
| AuthPolicy | `/Account/Login`, `/Account/SetupAdmin`, `/Attendee/Register` | 5 req/min |
| QrPolicy | `/Events/CheckInQr` | 30 req/min |

Exceeding limits returns 429 Too Many Requests.

---

## Anti-Forgery Tokens

All state-changing POST endpoints require `__RequestVerificationToken`:
- Included automatically in forms via `@Html.AntiForgeryToken()`
- For AJAX: read from `<input name="__RequestVerificationToken">` and send as header `RequestVerificationToken`

---

## File Uploads

### Avatar Upload (Profile Edit)
- **Max Size**: 2 MB
- **Allowed Types**: JPG, PNG, WebP (validated by magic bytes)
- **Storage**: `/wwwroot/uploads/avatars/{guid}.{ext}`
- **URL Format**: `/uploads/avatars/{guid}.{ext}`

### Magic Byte Validation
| Format | Header Bytes |
|--------|-------------|
| JPEG | `FF D8 FF` |
| PNG | `89 50 4E 47 0D 0A 1A 0A` |
| WebP | `52 49 46 46` ... `57 45 42 50` (RIFF....WEBP) |

---

## CSV Export Format

### Endpoint: `GET /Events/ExportAttendees/{eventId}`

**Response**: `text/csv; charset=utf-8` with UTF-8 BOM

**Headers**:
```
Ho ten,Ma sinh vien,Email,Ngay dang ky,Trang thai,Thoi gian check-in
```

**Status Values**:
- `Da dang ky` - Registered
- `Da check-in` - Checked in
- `Danh sach cho` - Waitlisted
- `Da huy` - Cancelled

**Example**:
```csv
"Nguyen Van A","SV001","a@test.com","2024-01-15 10:30:00","Da check-in","2024-01-20 08:45:00"
"Tran Thi B","SV002","b@test.com","2024-01-15 11:00:00","Danh sach cho",""
```

---

## Error Responses

### Model Validation Errors
Returned as View with `ModelState` errors displayed in form.

### TempData Messages
Flash messages after redirects:
- `TempData["Success"]` / `TempData["SuccessEn"]`
- `TempData["Error"]` / `TempData["ErrorEn"]`
- `TempData["EmailWarning"]` / `TempData["EmailWarningEn"]`
- `TempData["CommunitySuccessVi"]` / `TempData["CommunitySuccessEn"]`
- `TempData["CommunityErrorVi"]` / `TempData["CommunityErrorEn"]`
- `TempData["StudentSuccess"]` / `TempData["StudentError"]`
- `TempData["PasswordChanged"]` (bool)

---

## Query String Parameters

### Events Index
```
/Events?search=tech&from=2024-01-01&to=2024-12-31&status=active
```

### Calendar
```
/Events/Calendar?year=2024&month=1
```

### Community Board
```
/Community?page=2
```

---

## Security Headers (Production)

| Header | Value |
|--------|-------|
| Strict-Transport-Security | `max-age=31536000; includeSubDomains; preload` |
| X-Content-Type-Options | `nosniff` |
| X-Frame-Options | `DENY` |
| Referrer-Policy | `strict-origin-when-cross-origin` |
| Content-Security-Policy | Configured via middleware if needed |

---

## Example Usage

### Register for Event (Public)
```bash
# 1. Get registration form
curl -c cookies.txt "http://localhost:8080/Attendee/Register/1"

# 2. Submit registration (extract __RequestVerificationToken from form)
curl -b cookies.txt -c cookies.txt -X POST "http://localhost:8080/Attendee/Register" \
  -H "Content-Type: application/x-www-form-urlencoded" \
  -d "EventId=1&FullName=Test%20User&StudentId=TEST123&Email=test%40example.com&__RequestVerificationToken=..."
```

### Admin Login & Create Event
```bash
# 1. Login
curl -c cookies.txt -X POST "http://localhost:8080/Account/Login" \
  -H "Content-Type: application/x-www-form-urlencoded" \
  -d "Email=admin%40test.com&Password=AdminPass123!&RememberMe=false&__RequestVerificationToken=..."

# 2. Create event
curl -b cookies.txt -X POST "http://localhost:8080/Events/Create" \
  -H "Content-Type: application/x-www-form-urlencoded" \
  -d "Title=New%20Event&Description=Description&EventDate=2024-12-25T14:30&Location=Venue&MaxCapacity=100&IsActive=true&__RequestVerificationToken=..."
```

### QR Check-in
```bash
# Scan QR code (token from attendee success page)
curl -b cookies.txt -X POST "http://localhost:8080/Events/CheckInQr?eventId=1&token=abc123..."
```

---

## WebSocket / Real-time (Future)

Currently no WebSocket endpoints. Potential future additions:
- `/hubs/event` - SignalR hub for real-time attendee updates
- `/hubs/community` - Real-time post/comment notifications

---

## Versioning

No API versioning currently. All endpoints are part of the MVC application version.
Breaking changes deployed with application version increments.