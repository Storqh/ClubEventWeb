# Architecture Documentation

## System Context (C4 Level 1)

```mermaid
C4Context
    title System Context - ClubEventWeb
    
    Person(student, "Student", "Registers for events, checks in via QR")
    Person(admin, "Admin", "Manages events, staff, students, community")
    Person(staff, "Check-in Staff", "Scans QR codes for attendee check-in")
    
    System(clubevent, "ClubEventWeb", "ASP.NET Core MVC application for event management")
    
    System_Ext(sql, "SQL Server", "Stores events, attendees, users, posts")
    System_Ext(smtp, "SMTP Server", "Sends registration confirmations and waitlist promotions")
    
    Rel(student, clubevent, "Registers, views events, checks in", "HTTPS")
    Rel(admin, clubevent, "Full CRUD on events, users, community", "HTTPS")
    Rel(staff, clubevent, "Scans QR codes for check-in", "HTTPS")
    Rel(clubevent, sql, "Reads/writes data", "SQL/TDS")
    Rel(clubevent, smtp, "Sends emails", "SMTP/STARTTLS")
```

## Container Diagram (C4 Level 2)

```mermaid
C4Container
    title Container Diagram - ClubEventWeb
    
    Person(student, "Student")
    Person(admin, "Admin")
    Person(staff, "Check-in Staff")
    
    Container(web, "Web Application", "ASP.NET Core 10 MVC", "Serves Razor views, handles requests")
    ContainerDb(eventdb, "Event Database", "SQL Server 2022", "Events, attendees, posts, comments")
    ContainerDb(authdb, "Identity Database", "SQL Server 2022", "Users, roles, claims")
    ContainerExt(smtp, "SMTP Server", "Email delivery", "Sends transactional emails")
    
    Rel(student, web, "Uses", "HTTPS")
    Rel(admin, web, "Administers", "HTTPS")
    Rel(staff, web, "Scans QR", "HTTPS")
    Rel(web, eventdb, "Reads/writes", "EF Core / SQL")
    Rel(web, authdb, "Authenticates/Authorizes", "Identity / SQL")
    Rel(web, smtp, "Sends emails", "MailKit / SMTP")
```

## Component Diagram (C4 Level 3)

```mermaid
C4Component
    title Component Diagram - ClubEventWeb Web Application
    
    Container(web, "Web Application", "ASP.NET Core 10 MVC")
    
    Component(program, "Program.cs", "Entry point", "Configures DI, middleware, endpoints")
    
    Component(eventsCtrl, "EventsController", "Controller", "Event CRUD, attendees, check-in, QR, export")
    Component(accountCtrl, "AccountController", "Controller", "Login, SetupAdmin, ChangePassword, Logout")
    Component(adminCtrl, "AdminController", "Controller", "Staff/Student management")
    Component(attendeeCtrl, "AttendeeController", "Controller", "Registration, MyEvents, Success")
    Component(communityCtrl, "CommunityController", "Controller", "Posts, comments, board")
    Component(profileCtrl, "ProfileController", "Controller", "Profiles, avatars, directory")
    
    Component(emailSvc, "SmtpEventEmailService", "Service", "Email sending via MailKit")
    Component(emailOpt, "EmailSmtpOptions", "Options", "Validated SMTP configuration")
    
    Component(eventDb, "ClubEventDbContext", "DbContext", "Events, Attendees, ClubPosts, Comments")
    Component(authDb, "AuthDbContext", "DbContext", "Identity Users, Roles, Claims")
    
    Component(health, "EmailConfigurationHealthCheck", "Health Check", "Validates email config at startup")
    Component(rateLimit, "Rate Limiting Middleware", "Middleware", "Fixed-window limiting on auth/QR")
    Component(serilog, "Serilog", "Logging", "Structured logging to console & file")
    
    Rel(program, eventsCtrl, "Routes to")
    Rel(program, accountCtrl, "Routes to")
    Rel(program, adminCtrl, "Routes to")
    Rel(program, attendeeCtrl, "Routes to")
    Rel(program, communityCtrl, "Routes to")
    Rel(program, profileCtrl, "Routes to")
    
    Rel(eventsCtrl, eventDb, "Uses")
    Rel(eventsCtrl, emailSvc, "Uses")
    Rel(accountCtrl, authDb, "Uses")
    Rel(accountCtrl, emailSvc, "Uses")
    Rel(adminCtrl, authDb, "Uses")
    Rel(attendeeCtrl, eventDb, "Uses")
    Rel(attendeeCtrl, authDb, "Uses")
    Rel(attendeeCtrl, emailSvc, "Uses")
    Rel(communityCtrl, eventDb, "Uses")
    Rel(communityCtrl, authDb, "Uses")
    Rel(profileCtrl, authDb, "Uses")
    
    Rel(emailSvc, emailOpt, "Configured by")
    Rel(emailSvc, smtp, "Sends via")
    Rel(health, emailOpt, "Validates")
    Rel(serilog, program, "Configured in")
```

## Data Model (ER Diagram)

```mermaid
erDiagram
    EVENT ||--o{ ATTENDEE : "has"
    CLUB_POST ||--o{ CLUB_POST_COMMENT : "has"
    
    IDENTITY_USER ||--o{ ATTENDEE : "registers as student"
    IDENTITY_USER ||--o{ CLUB_POST : "authors"
    IDENTITY_USER ||--o{ CLUB_POST_COMMENT : "comments"
    IDENTITY_USER }|--o{ IDENTITY_ROLE : "has"
    IDENTITY_USER ||--o{ IDENTITY_USER_CLAIM : "has"
    IDENTITY_USER ||--o{ IDENTITY_USER_LOGIN : "has"
    IDENTITY_USER ||--o{ IDENTITY_USER_TOKEN : "has"
    IDENTITY_ROLE ||--o{ IDENTITY_ROLE_CLAIM : "has"
    
    EVENT {
        int Id PK
        string Title
        string Description
        datetime EventDate
        string Location
        int MaxCapacity
        bit IsActive
    }
    
    ATTENDEE {
        int Id PK
        int EventId FK
        string FullName
        string StudentId
        string Email
        datetime RegistrationDate
        bit IsWaitlisted
        bit IsCancelled
        bit IsCheckedIn
        datetime CheckInTime
        string CheckInToken
    }
    
    CLUB_POST {
        int Id PK
        string Title
        string Content
        string AuthorUserId FK
        string AuthorDisplayName
        datetime CreatedAt
        datetime UpdatedAt
    }
    
    CLUB_POST_COMMENT {
        int Id PK
        int PostId FK
        string Content
        string AuthorUserId FK
        string AuthorDisplayName
        datetime CreatedAt
        datetime UpdatedAt
    }
    
    IDENTITY_USER {
        string Id PK
        string UserName
        string Email
        bit EmailConfirmed
        string PasswordHash
        string SecurityStamp
        string ConcurrencyStamp
        string PhoneNumber
        bit PhoneNumberConfirmed
        bit TwoFactorEnabled
        datetime LockoutEnd
        bit LockoutEnabled
        int AccessFailedCount
    }
    
    IDENTITY_ROLE {
        string Id PK
        string Name
        string NormalizedName
        string ConcurrencyStamp
    }
    
    IDENTITY_USER_CLAIM {
        int Id PK
        string UserId FK
        string ClaimType
        string ClaimValue
    }
```

## Authentication & Authorization Flow

```mermaid
sequenceDiagram
    participant User
    participant WebApp
    participant Identity
    participant SQL
    
    User->>WebApp: GET /Account/Login
    WebApp-->>User: Login Form
    
    User->>WebApp: POST /Account/Login (email, password)
    WebApp->>Identity: SignInManager.PasswordSignInAsync
    Identity->>SQL: Validate credentials
    SQL-->>Identity: User + Claims
    Identity-->>WebApp: SignInResult
    
    alt Success + MustChangePassword
        WebApp-->>User: Redirect /Account/ChangeInitialPassword
    else Success + Student
        WebApp-->>User: Redirect /Attendee/MyEvents
    else Success + Admin/Staff
        WebApp-->>User: Redirect /Events
    else Failure
        WebApp-->>User: Login Form + Error
    end
    
    Note over WebApp: Rate Limited (5/min)
```

## Request Lifecycle

```mermaid
sequenceDiagram
    participant Client
    participant Middleware
    participant Controller
    participant Service
    participant Database
    
    Client->>Middleware: HTTP Request
    Middleware->>Middleware: HSTS (prod)
    Middleware->>Middleware: Rate Limiting
    Middleware->>Middleware: Serilog Request Logging
    Middleware->>Middleware: Authentication
    Middleware->>Middleware: Authorization
    Middleware->>Controller: Action Execution
    Controller->>Service: Business Logic
    Service->>Database: EF Core Queries
    Database-->>Service: Results
    Service-->>Controller: Results
    Controller-->>Middleware: ViewResult / Redirect
    Middleware->>Middleware: Serilog Response Logging
    Middleware-->>Client: HTTP Response
```

## Key Design Decisions

### Dual DbContext Pattern
- **ClubEventDbContext**: Domain data (Events, Attendees, Posts, Comments)
- **AuthDbContext**: Identity data (Users, Roles, Claims)
- Separation of concerns, independent migrations, clear ownership

### Waitlist Promotion (Serializable Transaction)
- Uses `IsolationLevel.Serializable` to prevent race conditions
- Atomic: cancel registration + promote waitlisted in single transaction
- Email sent after commit (best effort, logged if fails)

### QR Code Check-in
- Cryptographically random 16-byte token (32 hex chars)
- Token stored on Attendee, validated on check-in
- SVG QR code generated on-demand via `/Events/QrCode/{token}`

### Email Configuration Validation
- `EmailSmtpOptions` with DataAnnotations (`[Required]`, `[Range]`)
- Validated at startup via `ValidateOnStart()` - fails fast
- Health check endpoint validates config without sending

### Avatar Upload Security
- Magic byte validation (JPG: FF D8 FF, PNG: 89 50 4E 47, WebP: RIFF....WEBP)
- Size limit: 2 MB
- Stored in `/wwwroot/uploads/avatars/` with GUID names
- Cleanup on transaction rollback

### Rate Limiting Policies
- **AuthPolicy**: 5 requests/minute, queue limit 2 (Login, Register, SetupAdmin)
- **QrPolicy**: 30 requests/minute (CheckInQr endpoint)

## Scalability Considerations

| Aspect | Current | Scaling Path |
|--------|---------|--------------|
| Database | Single SQL Server | Read replicas, partitioning by date |
| Email | SMTP direct | Queue (Azure Service Bus, RabbitMQ) + background workers |
| Session | In-memory (cookie) | Distributed cache (Redis) for multi-instance |
| File Storage | Local wwwroot | Azure Blob / AWS S3 + CDN |
| Logging | File + Console | Seq, Elasticsearch, or Azure Monitor |

## Security Boundaries

```
┌─────────────────────────────────────────────────────────────┐
│                     Trusted Zone                            │
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────────┐  │
│  │ Web App      │  │ SQL Server   │  │ SMTP Server      │  │
│  │ (ASP.NET)    │◄─┤ (TDS, TLS)   │  │ (STARTTLS)       │  │
│  └──────────────┘  └──────────────┘  └──────────────────┘  │
└─────────────────────────────────────────────────────────────┘
                              ▲
                              │ HTTPS (TLS 1.2+)
                              ▼
┌─────────────────────────────────────────────────────────────┐
│                    Untrusted Zone                           │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌────────────────┐  │
│  │ Students │ │ Admins   │ │ Staff    │ │ Attackers      │  │
│  └──────────┘ └──────────┘ └──────────┘ └────────────────┘  │
└─────────────────────────────────────────────────────────────┘
```

## Technology Stack Summary

| Category | Technology | Version |
|----------|------------|---------|
| Framework | ASP.NET Core | 10.0 (Preview) |
| ORM | Entity Framework Core | 10.0.14 |
| Database | SQL Server | 2022 |
| Identity | ASP.NET Core Identity | 10.0.14 |
| Email | MailKit / MimeKit | 4.18.2 |
| QR Codes | QRCoder | 1.8.1 |
| UI Framework | Bootstrap | 5.3 |
| Logging | Serilog.AspNetCore | 8.0.1 |
| Health Checks | ASP.NET Core HealthChecks | 10.0 |
| Rate Limiting | ASP.NET Core RateLimiting | 10.0 |
| Testing | xUnit, Moq, AutoFixture | Latest |
| Integration Testing | Testcontainers | 3.8 |
| Containerization | Docker | Multi-stage |
| CI/CD | GitHub Actions | - |