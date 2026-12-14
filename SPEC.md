# Trakker — Project Specification & Architecture

## 1. Overview
**Trakker** is a personal, single-user hybrid workout tracking web application designed to log manual gym workouts (reusable routine templates + live session tracking) and automatically ingest running/biking activities from Strava in a future phase.
- **Target Hosting Budget:** $0/month using open-source software and AWS/PaaS free tiers.

## 2. Tech Stack & Deployment Architecture
- **Frontend:** Angular (SPA / PWA-ready) hosted on **AWS S3 + CloudFront**.
- **Backend API:** **ASP.NET Core Web API** configured as a single serverless function ("Lambdalith") using `Amazon.Lambda.AspNetCoreServer.Hosting` (`LambdaEventSource.HttpApi`), exposed publicly over HTTPS via an **AWS Lambda Function URL** (Auth: `NONE` on AWS, secured via JWT inside ASP.NET Core).
- **Database:** **PostgreSQL** hosted on **Neon** (free tier), accessed via **Entity Framework Core** (`Npgsql.EntityFrameworkCore.PostgreSQL`).
- **Authentication:** Social login via **Google Sign-In** and **Sign in with Apple** (ID token validation in ASP.NET Core issuing an app JWT).
- **CI/CD:** **GitHub Actions** in a monorepo (`ui/`, `api/`, `infra/`) using keyless AWS OIDC (`aws-actions/configure-aws-credentials`):
  - `deploy-api.yml`: Runs `dotnet test`, builds an EF Core migration bundle (`dotnet ef migrations bundle`) to apply schema updates against Neon, and deploys the zip package to AWS Lambda.
  - `deploy-ui.yml`: Runs `ng build --configuration production`, syncs `dist/` to S3, and invalidates CloudFront (`/*`).

## 3. Core Functional Requirements (MVP)
1. **Authentication:** Users sign in using their Google or Apple account. Both OAuth providers map to a single user profile via email/identity linking.
2. **Exercise Catalog:** Pre-seeded with **30 initial workout/exercise types** across strength, core, and cardio/mobility (`weight_reps`, `bodyweight_reps`, `duration`, `distance_duration`), plus ability to add custom exercises.
3. **Routine Builder:** Users create reusable workout templates (e.g., "Push Day", "Upper & Core") by selecting exercises from the catalog and setting target sets, reps, weight, or duration.
4. **Live Workout Tracking:**
   - Pressing **Begin** on a routine instantiates a live `in_progress` workout session, copying routine exercises into session exercises and pre-generating editable set rows without mutating the underlying routine template.
   - During a live workout, users can update reps, weight, duration, and completion state for individual sets, or **add exercises on the fly**.
   - Pressing **Finish** marks the session `completed`, calculates total duration, and persists all workout data.
5. **Home Page:** Queries a single unified `workout_sessions` feed (`status = 'completed'`, ordered by `started_at DESC`) to display recent workouts across both manual gym logs and future Strava activities.
6. **Future Strava Readiness:** `workout_sessions` includes `source` (`manual` | `strava`), `activity_type`, `distance_meters`, `elevation_gain_m`, `external_activity_id` (unique for webhook idempotency), and `external_metadata` (`JSONB`).

## 4. PostgreSQL Database Schema

```sql
CREATE EXTENSION IF NOT EXISTS "pgcrypto";

CREATE TABLE users (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email           VARCHAR(255) UNIQUE NOT NULL,
    display_name    VARCHAR(120) NOT NULL,
    preferred_unit  VARCHAR(10) NOT NULL DEFAULT 'lbs',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE user_identities (
    id                UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id           UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    provider          VARCHAR(30) NOT NULL, -- 'google', 'apple', 'strava'
    provider_user_id  VARCHAR(255) NOT NULL,
    access_token      TEXT,
    refresh_token     TEXT,
    token_expires_at  TIMESTAMPTZ,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (provider, provider_user_id)
);

CREATE TABLE exercises (
    id               UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    created_by       UUID REFERENCES users(id) ON DELETE CASCADE, -- NULL = seeded default
    name             VARCHAR(120) NOT NULL,
    category         VARCHAR(50) NOT NULL,  -- 'strength', 'core', 'cardio', 'mobility'
    muscle_group     VARCHAR(50),
    tracking_type    VARCHAR(30) NOT NULL DEFAULT 'weight_reps', -- 'weight_reps', 'bodyweight_reps', 'duration', 'distance_duration'
    default_rest_sec INT DEFAULT 90,
    created_at       TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE routines (
    id          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id     UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    name        VARCHAR(120) NOT NULL,
    notes       TEXT,
    is_archived BOOLEAN NOT NULL DEFAULT FALSE,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE routine_exercises (
    id             UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    routine_id     UUID NOT NULL REFERENCES routines(id) ON DELETE CASCADE,
    exercise_id    UUID NOT NULL REFERENCES exercises(id) ON DELETE RESTRICT,
    sort_order     INT NOT NULL DEFAULT 0,
    target_sets    INT NOT NULL DEFAULT 3,
    target_reps    INT,
    target_weight  NUMERIC(6,2),
    target_sec     INT,
    notes          TEXT
);

CREATE TABLE workout_sessions (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id              UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    routine_id           UUID REFERENCES routines(id) ON DELETE SET NULL,
    title                VARCHAR(150) NOT NULL,
    source               VARCHAR(20) NOT NULL DEFAULT 'manual', -- 'manual' | 'strava'
    activity_type        VARCHAR(40) NOT NULL DEFAULT 'strength', -- 'strength', 'run', 'ride', 'hike'
    status               VARCHAR(20) NOT NULL DEFAULT 'in_progress', -- 'in_progress' | 'completed' | 'discarded'
    started_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    completed_at         TIMESTAMPTZ,
    duration_seconds     INT,
    distance_meters      NUMERIC(10,2),
    elevation_gain_m     NUMERIC(8,2),
    external_activity_id VARCHAR(100) UNIQUE,
    external_metadata    JSONB,
    notes                TEXT,
    created_at           TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX idx_workout_sessions_user_recent
    ON workout_sessions (user_id, started_at DESC)
    WHERE status = 'completed';

CREATE TABLE session_exercises (
    id               UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    session_id       UUID NOT NULL REFERENCES workout_sessions(id) ON DELETE CASCADE,
    exercise_id      UUID NOT NULL REFERENCES exercises(id) ON DELETE RESTRICT,
    sort_order       INT NOT NULL DEFAULT 0,
    added_on_the_fly BOOLEAN NOT NULL DEFAULT FALSE,
    notes            TEXT
);

CREATE TABLE exercise_sets (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    session_exercise_id  UUID NOT NULL REFERENCES session_exercises(id) ON DELETE CASCADE,
    set_number           INT NOT NULL,
    reps                 INT,
    weight               NUMERIC(6,2),
    duration_seconds     INT,
    rpe                  NUMERIC(3,1),
    is_warmup            BOOLEAN NOT NULL DEFAULT FALSE,
    is_completed         BOOLEAN NOT NULL DEFAULT FALSE,
    completed_at         TIMESTAMPTZ
);

CREATE INDEX idx_session_exercises_session ON session_exercises(session_id, sort_order);
CREATE INDEX idx_exercise_sets_exercise ON exercise_sets(session_exercise_id, set_number);