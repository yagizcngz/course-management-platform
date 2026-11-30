# Course Management Platform — Fullstack EdTech & Learning Management Platform

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![React 19](https://img.shields.io/badge/React-19.2-61DAFB?logo=react&logoColor=black)](https://react.dev/)
[![TypeScript](https://img.shields.io/badge/TypeScript-5.x-3178C6?logo=typescript&logoColor=white)](https://www.typescriptlang.org/)
[![Tailwind CSS v4](https://img.shields.io/badge/Tailwind_CSS-v4-06B6D4?logo=tailwindcss&logoColor=white)](https://tailwindcss.com/)
[![EF Core](https://img.shields.io/badge/Entity_Framework_Core-10.0-512BD4?logo=nuget&logoColor=white)](https://learn.microsoft.com/ef/core/)
[![License: All rights reserved](https://img.shields.io/badge/License-All_rights_reserved-red.svg)](LICENSE)

A modern, role-based educational management and online course platform built with an **ASP.NET Core Web API** backend and a **React + TypeScript + TanStack** frontend. The platform provides end-to-end workflows for students, teachers, and system administrators, featuring real-time enrollment validation, teacher branch eligibility matching, a course wallet with refunds, support ticketing, analytics dashboards, a community forum and messages, and seamless bilingual (EN / TR) localization.

> **Live demo: [e-kurs-demo.vercel.app](https://e-kurs-demo.vercel.app)**. Open it as a [student](https://e-kurs-demo.vercel.app/?demo=student), an [instructor](https://e-kurs-demo.vercel.app/?demo=teacher) or an [admin](https://e-kurs-demo.vercel.app/?demo=admin), or sign in with any password. The demo runs in the browser on a snapshot of sample data, so nothing you change is saved.

---

## Screenshots

| | |
|---|---|
| ![Landing page with the 3D course book](.github/screenshots/landing.jpg) **Landing page:** featured courses in a 3D book | ![Course catalogue](.github/screenshots/catalog.jpg) **Catalogue:** search and filter all courses |
| ![Student home with badges and recommended courses](.github/screenshots/student-dashboard.jpg) **Student home:** badges and recommendations | ![Lesson player with progress](.github/screenshots/course-player.jpg) **Lesson player:** watch-time based completion |
| ![Wallet with purchases and refunds](.github/screenshots/wallet.jpg) **Wallet:** purchases, 7-day refunds, history | ![Community forum](.github/screenshots/community.jpg) **Community:** topic channels and threads |
| ![Instructor analytics panel](.github/screenshots/instructor-panel.jpg) **Instructor panel:** per-course analytics | ![Admin reports](.github/screenshots/admin-reports.jpg) **Admin reports:** students, teachers, courses, enrollments |

---

## Overview & Features

### Role-Based Portals & Capabilities

#### 1. System Administrator
* **Dashboard & Financial Metrics:** Real-time summary cards for total students, teachers, active courses, and platform revenue.
* **Teaching Request Approvals:** Review course assignment applications from teachers with verified branch compatibility.
* **Student & Teacher Management:** Advanced data tables with inline search, multi-select batch deletion, and profile inspection modals.
* **Support Ticket Center:** Multi-tab support inbox (Pending / Resolved) with in-app reply dispatching and soft-deletion controls.
* **Audit & Reports:** Detailed enrollment logs and system announcements.

#### 2. Instructors (Teachers)
* **Taught Courses Portal:** Overview of active assigned courses, enrolled students, and classroom capacity.
* **Course Teaching Applications:** Browse unassigned courses and submit teaching requests strictly validated against instructor certification branches.
* **Direct Enrollment Tracking:** View attendee rosters per course with student numbers and enrollment dates.
* **Support Requests:** Dedicated portal to submit technical or administrative questions directly to the admin desk.

#### 3. Students
* **Course Catalog & Search:** Explore featured, active, and upcoming courses with dynamic pricing and instructor details.
* **One-Click Enrollment:** Real-time capacity checks (safe under parallel joins) and duplicate enrollment prevention.
* **Wallet:** Buy courses from a wallet balance; a purchase can be refunded once within 7 days, even after finishing the course. The instructor's share (`TEACHER_SHARE_PERCENT`, default 70%) is credited and reversed with it. Top-ups are simulated and only enabled outside Production.
* **My Courses Dashboard:** Active course cards with instructor contacts and quick access.
* **Support Ticket Tracking:** Dual-tab status tracker (Pending / Resolved) to view submitted inquiries and admin responses.
* **Personal Profile Management:** Editable bio, personal details, and avatar image uploads.
* **Genuine Lesson Completion:** Video lessons count only the seconds actually watched (skipping ahead is blocked until the lesson is done, playback above 2x does not count); 85% must be watched before a lesson completes, checked by the API too.
* **Badges:** Earned badges with up to five pinned to the public profile.

#### 4. Community (everyone)
* **Topic Forum (`/topluluk`):** Six channels (software, maths, science, design, career, general). Guests read threads and open member profiles; members post, reply and like.
* **Messages & Friends (`/mesajlar`):** Friend requests, one-to-one messages with unread counts, and quick links to the channels.
* **Public Profile Cards:** Avatar, bio, role, featured badges, ongoing and completed courses (hidden when the profile is private; admins always see them in the student and teacher panels).

---

## Tech Stack

### Backend (`/backend`)
* **Framework:** ASP.NET Core Web API (.NET 10)
* **Architecture:** N-Tier / Clean Architecture (`API`, `Business`, `Core`, `DataAccess`)
* **ORM:** Entity Framework Core 10 (Code-First with Migrations)
* **Database:** Microsoft SQL Server / LocalDB
* **Authentication:** JWT whose subject is the immutable user id; every request re-checks the account, its role and a password stamp, so a closed account, a revoked role or a password change ends old tokens at once
* **Security & Validation:**
  * FluentValidation with automatic pipeline validation
  * BCrypt.Net for secure password hashing
  * Email changes confirmed with a code sent to the new address; account deletion asks for the password
  * Uploads checked by their content (file signatures), not just the extension
  * Rate limits on sign-in, sign-up, account changes, community posts, uploads and the support form
  * CORS security policies, security headers and global exception middleware
  * Soft-delete with EF Core Global Query Filters (`IsDeleted`, `IsDeletedByAdmin`)
* **Services & Background Tasks:**
  * SMTP Email Service integration
  * Background cleanup worker (`SoftDeleteCleanupService`)
  * Multipart file upload pipeline for user avatars

### Frontend (`/frontend`)
* **Core:** React 19, TypeScript
* **Routing:** `@tanstack/react-router` with type-safe route trees
* **Build Tool:** Vite with TanStack Start
* **Styling & UI:** Tailwind CSS v4, Radix UI primitives, Lucide React icons
* **Internationalization:** `i18next` & `react-i18next` (Seamless English / Turkish runtime toggle)
* **Notifications:** Sonner toasts
* **Server state:** TanStack Query

---

## Project Architecture

```
course-management-platform/
├── backend/
│   ├── EdTechApi.API/           # HTTP Controllers, Middlewares, DI Setup, Program.cs
│   │   ├── Controllers/         # Auth, Courses, Students, Teachers, Requests, etc.
│   │   ├── Middlewares/         # Global Exception Handler Middleware
│   │   └── appsettings.example.json # Safe configuration template
│   ├── EdTechApi.Business/      # Core Business Logic & Services
│   │   ├── Services/            # CourseService, StudentService, EmailService, etc.
│   │   ├── ValidationRules/     # FluentValidation Validators
│   │   └── BackgroundJobs/      # Scheduled cleanup hosted services
│   ├── EdTechApi.Core/          # Domain Entities, DTOs & Interfaces
│   │   └── Entities/            # Course, User, Student, Teacher, SupportRequest, etc.
│   └── EdTechApi.DataAccess/    # EF Core DbContext, Migrations & Database Configurations
│
├── frontend/
│   ├── src/
│   │   ├── components/          # Reusable UI components (Sidebar, PageHeader, Modal, etc.)
│   │   ├── locales/             # en.json and tr.json translation dictionaries
│   │   ├── routes/              # TanStack type-safe file routes
│   │   │   ├── _authenticated.tsx         # Auth guard & token expiration check
│   │   │   ├── _authenticated.dashboard.tsx
│   │   │   ├── _authenticated.istekler.tsx # Admin request management
│   │   │   ├── _authenticated.yardim.tsx   # Help & Support ticket submission
│   │   │   └── ...
│   │   └── lib/                 # Utility functions & helpers
│   ├── scripts/                 # Frontend tests and the i18n check
│   └── package.json
└── README.md
```

---

## Getting Started

### Prerequisites
* [.NET 10 SDK](https://dotnet.microsoft.com/download)
* [Node.js (v22+)](https://nodejs.org/) & `npm`
* [SQL Server](https://www.microsoft.com/sql-server) or SQL Server Express / LocalDB

---

### Demo data

In `Development` with `Seed:DemoUsers=true`, `dotnet run` applies the migrations and seeds the demo catalog, accounts (`demo_admin`, `demo_teacher`, `demo_student`; password = `Seed:DemoPassword`), forum threads, friendships and messages. `dotnet run -- --seed-only` does the same and exits.

Without .NET, [`database/seed-demo.sql`](database/seed-demo.sql) builds the same schema and data in SQL Server. It is safe to run more than once, and its demo accounts use the password `Demo-2026!` (local use only):

```bash
sqlcmd -S localhost\SQLEXPRESS -E -C -Q "CREATE DATABASE EdTechDB"
```

```bash
sqlcmd -S localhost\SQLEXPRESS -E -C -d EdTechDB -i database/seed-demo.sql
```

`database/export-seed.ps1` regenerates the file from a freshly seeded throwaway database (steps in the script header).

---

### 1. Backend Setup

1. **Navigate to the API directory:**
   ```bash
   cd backend/EdTechApi.API
   ```

2. **Configure App Settings:**
   Copy the example settings template to create your local `appsettings.json`:
   ```bash
   cp appsettings.example.json appsettings.json
   ```
   Open `appsettings.json` and adjust your connection string and credentials:
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Server=localhost\\SQLEXPRESS;Database=EdTechDB;Trusted_Connection=True;TrustServerCertificate=True;"
     },
     "Jwt": {
       "Key": "YOUR_SUPER_SECRET_KEY_AT_LEAST_32_CHARACTERS!",
       "Issuer": "EdTechApi",
       "Audience": "EdTechApiUsers"
     }
   }
   ```

3. **Apply Database Migrations:**
   ```bash
   dotnet ef database update -p ../EdTechApi.DataAccess/EdTechApi.DataAccess.csproj -s EdTechApi.API.csproj
   ```

4. **Run the API:**
   ```bash
   dotnet run
   ```
   *The API will start listening at `http://localhost:5157`.*

---

### 2. Frontend Setup

1. **Navigate to the frontend directory:**
   ```bash
   cd frontend
   ```

2. **Install dependencies:**
   ```bash
   npm install
   ```

3. **Launch the development server:**
   ```bash
   npm run dev
   ```
   *The client application will open at `http://localhost:8080`.*

The frontend calls the API at `http://localhost:5157` by default; a build for another host sets `VITE_API_BASE` (see `frontend/.env.example`).

---

## Authentication & Roles

* **Student (`User`):** Public sign-up (`POST /api/auth/register`, e-mail code required) always creates a student. Choosing "instructor" adds a branch and bio and sends an application to the admins; the account stays a student until it is approved.
* **Teacher (`Teacher`):** Created by an admin (`POST /api/auth/admin-create`) or by approving an application.
* **Administrator (`Admin`):** The first one comes from `Seed:AdminUsername` / `Seed:AdminPassword` when no admin exists; after that only a signed-in admin can create another (Settings → System → Administrators). There are no registration codes.

Tokens identify the account by its id, so renaming an account cannot hand its sessions to whoever takes the old name. A token is rejected on every request once its account is closed, its role is revoked or its password changes. Closing an account removes its lesson progress, pending applications, friendships and likes at once; wallet history stays for the reports. `SoftDeleteCleanupService` permanently removes soft-deleted students, teachers and courses, and closed accounts without wallet history, after 30 days.

---

## Localization (i18n)

The application supports real-time language toggling between **English (EN)** and **Turkish (TR)** without page reloads. All labels, table headers, forms, dynamic course categories, and backend validation errors are mapped through centralized dictionary stores in `frontend/src/locales/` (API messages through `src/lib/errorTranslator.ts`).

```bash
npm run i18n:check
```

fails when a key is missing in one language, an English value is still Turkish, a `t("key")` in the code has no entry, or an API error message has no translation rule. `npm run i18n:sync` first fills missing keys from `scripts/i18n-dictionary.json`.

## Tests

* Backend: `dotnet test backend/EdTechApi.Tests` (xUnit, in-memory SQLite: wallet, sign-up, roles, token identity, email change, uploads, account closing and cleanup, forum, friends, messages, badges, video completion).
* Frontend: `npm test` in `frontend` runs Node's test runner (`scripts/*.test.ts`: watch-progress rules, course filters, search, badges and the book scene's no-collision layout) and then Vitest (component and hook tests under `src`), plus `npm run typecheck`, `npm run build`, `npm run lint` and `npm run i18n:check`.

---

## License

All rights reserved. The source is public so it can be read and evaluated, and the demo can be tried; copying, modifying, redistributing or deploying it needs written permission. See [LICENSE](LICENSE).

---

## Author

**Yağız Cengiz**
* GitHub: [@yagizcngz](https://github.com/yagizcngz)
* Email: [yagizcengiz55@gmail.com](mailto:yagizcengiz55@gmail.com)
