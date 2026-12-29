# Trakker AI Coach — Feature Specification & Architecture

## 1. Overview
The **Trakker AI Coach** is an agentic fitness coaching feature built into Trakker. It uses the **Google Gemini API (Free Tier)** to reason over unified workout data (`workout_sessions` from both manual gym logs and Strava runs/rides), answer natural-language questions, provide recovery-aware daily workout recommendations, and propose new or updated gym routines.

- **Target User:** Single-user MVP.
- **Target Hosting / AI Budget:** $0/month (runs inside the existing ASP.NET Core AWS Lambda + Neon PostgreSQL + Google Gemini API Free Tier).

---

## 2. Scope

### In-Scope (MVP)
1. **Conversational Q&A ("Ask Coach"):** Ask questions grounded in your actual workout history (e.g., volume trends, estimated 1RM, run/ride load vs. leg training, exercise form/programming advice).
2. **Daily Workout Recommendation:** A Home page card recommending what to train today (or whether to rest/deload) based on recent gym sessions and Strava cardio load.
3. **Routine Builder (Propose → Confirm):** Ask the coach to generate a routine using Trakker's `exercises` catalog. The coach returns a structured draft card that the user can review and save with one click.

### Out-of-Scope (Future Phases)
- **Live Workout Copilot:** Real-time mid-session set adjustments, RPE auto-regulation, and on-the-fly equipment swaps during `in_progress` sessions.
- **Proactive Background Triggers:** Automatic Strava webhook digests or scheduled weekly email/push check-ins.
- **Multi-User Quotas & Billing:** Per-user token metering or paid subscription tiers.

---

## 3. Architecture & Data Flow

```text
Angular UI ("Ask Coach" Drawer / Home Card)
   │  HTTPS + App JWT
   ▼
ASP.NET Core API (Trakker.Api on AWS Lambda)
   │  1. Validates JWT & loads user_id
   │  2. Sends prompt + tool declarations to Gemini API
   │  3. Executes requested read/draft tools via EF Core (Neon PostgreSQL)
   │  4. Returns final response (+ optional structured routine draft)
   ▼
Google Gemini API (Free Tier — Flash / Flash-Lite via REST)
```

### Key Design Principles
- **No Raw SQL from the LLM:** The model only invokes deterministic, strongly-typed C# tool functions scoped to the authenticated `user_id`.
- **Human-in-the-Loop Writes:** The coach never mutates `routines` or `workout_sessions` directly. `propose_routine` returns a structured JSON preview; the Angular UI saves it via the standard Routines API only after user confirmation.
- **Recommendation Caching:** Daily Home page recommendations are cached (keyed by `user_id` + date + latest completed `workout_session.id`) so page refreshes do not consume Gemini RPM/RPD quota.

---

## 4. Configuration & Security
- **API Key Storage:**
  - Local: `Gemini:ApiKey` in `api/Trakker.Api/appsettings.Development.json` (gitignored) or user secrets.
  - Production: AWS Lambda environment variable / SSM Parameter Store configured in `infra/template.yaml`.
  - Never expose the Gemini API key to the Angular frontend.
- **Model Selection:** Configurable via `Gemini:Model` (e.g., Gemini Flash / Flash-Lite free-tier model) so the model can be upgraded without code changes.
- **Privacy Note:** Google Gemini API Free Tier terms allow Google to use prompts/outputs for product improvement. Switching to a Paid Tier billing account in Google AI Studio later enables data-privacy guarantees with zero code changes.

---

## 5. Backend API Endpoints (`Trakker.Api`)

All endpoints require a valid App JWT (`Authorization: Bearer <token>`).

### `POST /api/coach/chat`
Handles conversational Q&A and routine generation requests.
- **Request:**
  ```json
  {
    "message": "My legs are sore from yesterday's run. What should I do today?",
    "history": [
      { "role": "user", "content": "..." },
      { "role": "model", "content": "..." }
    ]
  }
  ```
- **Response:**
  ```json
  {
    "reply": "You logged a 12 km run yesterday...",
    "proposedRoutine": null
  }
  ```
  *(When the coach invokes `propose_routine`, `proposedRoutine` contains the structured routine name, notes, and matched `exercise_id` items with target sets/reps/weight/duration.)*

### `GET /api/coach/recommendation`
Returns today's workout recommendation for the Home page card.
- Checks cache first; if no cached entry exists for today + the latest completed `workout_session`, calls Gemini with recent session context and stores the result.
- Supports `?refresh=true` to manually regenerate.

---

## 6. Agentic Tools (Gemini Function Declarations)

The backend exposes the following read/draft tools to Gemini during a `/chat` or `/recommendation` turn:

| Tool Name | Purpose | Data Source (`SPEC.md` Tables) |
| :--- | :--- | :--- |
| `get_recent_sessions(days)` | Returns completed gym & Strava sessions (`title`, `source`, `activity_type`, `started_at`, `duration_seconds`, `distance_meters`, `elevation_gain_m`, exercises, and set summaries). | `workout_sessions`, `session_exercises`, `exercise_sets` |
| `get_exercise_history(exercise_name, limit)` | Returns recent sets (`weight`, `reps`, `duration_seconds`, `rpe`, `is_warmup`) for a specific movement to analyze progression or estimate 1RM. | `exercises`, `session_exercises`, `exercise_sets`, `workout_sessions` |
| `get_routines()` | Lists the user's active (non-archived) routines and their target exercises/sets/reps. | `routines`, `routine_exercises`, `exercises` |
| `get_exercise_catalog(category, muscle_group)` | Searches available exercises so proposed routines use valid `exercise_id`s from Trakker's catalog. | `exercises` |
| `propose_routine(name, notes, exercises[])` | Validates exercise IDs against the catalog and returns a structured draft routine for UI confirmation. | `exercises` (read-only validation) |

---

## 7. Database Additions (Optional / Lightweight)

To support Home page caching without hitting Gemini on every page load:

```sql
CREATE TABLE coach_recommendations (
    id                 UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id            UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    recommendation_date DATE NOT NULL,
    last_session_id    UUID REFERENCES workout_sessions(id) ON DELETE SET NULL,
    summary            TEXT NOT NULL,
    suggested_routine_id UUID REFERENCES routines(id) ON DELETE SET NULL,
    created_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (user_id, recommendation_date)
);
```

*(MVP chat history can be held in Angular client state per session and sent in `history`, avoiding extra chat-storage tables until multi-device history is needed.)*

---

## 8. Frontend UX (`ui/`)

1. **Home Page — "Today's Recommendation" Card:**
   - Displays a concise coaching summary (2–4 sentences) and, if applicable, a quick-start button for the suggested routine (e.g., **Begin "Upper & Core"**) plus a **Refresh** icon.
2. **Global "Ask Coach" Drawer / Modal:**
   - Accessible from the main navigation bar.
   - Includes starter prompt chips (e.g., *"What should I do today?"*, *"Summarize my last 7 days"*, *"Build a 40-min Push Day"*).
3. **Routine Proposal Card (Inside Chat):**
   - Renders `proposedRoutine` with exercise list, target sets/reps/weight, and a **Save to Routines** button that calls the existing `POST /api/routines` endpoint.

---

## 9. Free-Tier Guardrails & Error Handling
- **Tool-Loop Cap:** Limit Gemini function-calling round-trips to a maximum of **5 iterations** per request to prevent runaway loops.
- **Rate Limit (`429`) Handling:** If Gemini returns `429 Too Many Requests`, return a friendly retry message to the UI (`"Coach is cooling down—try again in a minute."`) without crashing or retrying aggressively.
- **Lambda Timeout:** Set a 15–20 second `HttpClient` timeout for Gemini API calls so requests fail cleanly within AWS Lambda limits.
