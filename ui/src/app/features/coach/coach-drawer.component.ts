import { Component, EventEmitter, Input, Output, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  CoachChatMessageDto,
  ProposedRoutineDto
} from '../../core/models/trakker.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';

interface UiChatMessage {
  role: 'user' | 'model';
  content: string;
  proposedRoutine?: ProposedRoutineDto | null;
  savedRoutineId?: string | null;
  savingRoutine?: boolean;
}

@Component({
  selector: 'app-coach-drawer',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    @if (open) {
      <div class="drawer-backdrop" (click)="close.emit()"></div>
      <aside class="drawer" aria-label="Ask Coach">
        <div class="drawer-header">
          <div>
            <div class="drawer-title">✨ Trakker Coach</div>
            <div class="drawer-subtitle">Grounded in your gym &amp; cardio history</div>
          </div>
          <button type="button" class="btn btn-sm" (click)="close.emit()">Close</button>
        </div>

        <div class="drawer-body">
          @if (messages().length === 0) {
            <div class="starter-wrap">
              <p class="starter-hint">Ask about your training load, progression, or generate a new routine:</p>
              <div class="chip-list">
                @for (prompt of starterPrompts; track prompt) {
                  <button
                    type="button"
                    class="chip"
                    [disabled]="sending()"
                    (click)="sendPrompt(prompt)"
                  >
                    {{ prompt }}
                  </button>
                }
              </div>
            </div>
          }

          @for (msg of messages(); track $index) {
            <div class="msg" [class.msg-user]="msg.role === 'user'" [class.msg-model]="msg.role === 'model'">
              <div class="msg-bubble">{{ msg.content }}</div>

              @if (msg.proposedRoutine; as draft) {
                <div class="draft-card">
                  <div class="draft-head">
                    <strong>{{ draft.name }}</strong>
                    <span class="badge">{{ draft.exercises.length }} exercises</span>
                  </div>
                  @if (draft.notes) {
                    <p class="draft-notes">{{ draft.notes }}</p>
                  }
                  <ul class="draft-list">
                    @for (ex of draft.exercises; track ex.exerciseId + '-' + $index) {
                      <li>
                        <span>{{ ex.exerciseName }}</span>
                        <span class="draft-target">
                          {{ ex.targetSets }}×{{ ex.targetReps ?? (ex.targetSec ? ex.targetSec + 's' : '—') }}
                          @if (ex.targetWeight) {
                            &#64; {{ ex.targetWeight }} {{ auth.preferredUnit() }}
                          }
                        </span>
                      </li>
                    }
                  </ul>
                  <div class="draft-actions">
                    @if (msg.savedRoutineId) {
                      <a [routerLink]="['/routines', msg.savedRoutineId]" (click)="close.emit()" class="btn btn-sm">
                        Saved ✓ View Routine →
                      </a>
                    } @else {
                      <button
                        type="button"
                        class="btn btn-primary btn-sm"
                        [disabled]="msg.savingRoutine"
                        (click)="saveProposedRoutine(msg, draft)"
                      >
                        {{ msg.savingRoutine ? 'Saving...' : 'Save to Routines' }}
                      </button>
                    }
                  </div>
                </div>
              }
            </div>
          }

          @if (sending()) {
            <div class="msg msg-model">
              <div class="msg-bubble msg-thinking">Thinking...</div>
            </div>
          }

          @if (error()) {
            <div class="error-banner">{{ error() }}</div>
          }
        </div>

        <form class="drawer-footer" (ngSubmit)="submit()">
          <input
            type="text"
            name="coachPrompt"
            [(ngModel)]="draftInput"
            placeholder="Ask your coach..."
            [disabled]="sending()"
            autocomplete="off"
          />
          <button type="submit" class="btn btn-primary" [disabled]="sending() || !draftInput.trim()">
            Send
          </button>
        </form>
      </aside>
    }
  `,
  styles: [`
    .drawer-backdrop {
      position: fixed;
      inset: 0;
      z-index: 50;
      background: rgba(5, 8, 14, 0.65);
      backdrop-filter: blur(3px);
    }
    .drawer {
      position: fixed;
      top: 0;
      right: 0;
      bottom: 0;
      width: min(440px, 100vw);
      z-index: 60;
      background: var(--bg-elevated);
      border-left: 1px solid var(--border);
      display: flex;
      flex-direction: column;
    }
    .drawer-header {
      padding: 0.9rem 1rem;
      border-bottom: 1px solid var(--border);
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }
    .drawer-title {
      font-weight: 700;
      font-size: 1.02rem;
      color: var(--accent);
    }
    .drawer-subtitle {
      font-size: 0.78rem;
      color: var(--text-muted);
    }
    .drawer-body {
      flex: 1;
      overflow-y: auto;
      padding: 1rem;
      display: flex;
      flex-direction: column;
      gap: 0.85rem;
    }
    .starter-hint {
      margin: 0 0 0.65rem;
      font-size: 0.88rem;
      color: var(--text-muted);
    }
    .chip-list {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }
    .chip {
      padding: 0.45rem 0.75rem;
      border-radius: 999px;
      border: 1px solid var(--border-strong);
      background: var(--bg-card);
      color: var(--text);
      font-size: 0.84rem;
      cursor: pointer;
      &:hover:not(:disabled) {
        border-color: var(--accent);
      }
    }
    .msg {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
    }
    .msg-user {
      align-items: flex-end;
    }
    .msg-model {
      align-items: flex-start;
    }
    .msg-bubble {
      max-width: 90%;
      padding: 0.65rem 0.85rem;
      border-radius: 12px;
      font-size: 0.9rem;
      line-height: 1.45;
      white-space: pre-line;
      background: var(--bg-card);
      border: 1px solid var(--border);
    }
    .msg-user .msg-bubble {
      background: rgba(34, 211, 238, 0.14);
      border-color: rgba(34, 211, 238, 0.35);
    }
    .msg-thinking {
      color: var(--text-muted);
      font-style: italic;
    }
    .draft-card {
      width: 100%;
      padding: 0.85rem;
      border-radius: 12px;
      background: var(--bg-card);
      border: 1px solid rgba(34, 211, 238, 0.35);
    }
    .draft-head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
      margin-bottom: 0.4rem;
    }
    .draft-notes {
      margin: 0 0 0.55rem;
      font-size: 0.82rem;
      color: var(--text-muted);
    }
    .draft-list {
      list-style: none;
      margin: 0 0 0.75rem;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 0.35rem;
      li {
        display: flex;
        justify-content: space-between;
        gap: 0.5rem;
        font-size: 0.84rem;
      }
    }
    .draft-target {
      color: var(--text-muted);
      white-space: nowrap;
    }
    .drawer-footer {
      padding: 0.75rem 1rem calc(0.75rem + env(safe-area-inset-bottom));
      border-top: 1px solid var(--border);
      display: flex;
      gap: 0.5rem;
      input {
        flex: 1;
        padding: 0.55rem 0.75rem;
        border-radius: var(--radius-sm);
        border: 1px solid var(--border-strong);
        background: var(--bg-input);
      }
    }
  `]
})
export class CoachDrawerComponent {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  @Input() open = false;
  @Output() readonly close = new EventEmitter<void>();

  readonly messages = signal<UiChatMessage[]>([]);
  readonly sending = signal(false);
  readonly error = signal<string | null>(null);
  draftInput = '';

  readonly starterPrompts = [
    'What should I do today?',
    'Summarize my last 7 days',
    'Build a 40-min Push Day'
  ];

  submit(): void {
    const text = this.draftInput.trim();
    if (!text || this.sending()) return;
    this.draftInput = '';
    this.sendPrompt(text);
  }

  sendPrompt(text: string): void {
    const history: CoachChatMessageDto[] = this.messages().map((m) => ({
      role: m.role,
      content: m.content
    }));

    this.messages.update((prev) => [...prev, { role: 'user', content: text }]);
    this.sending.set(true);
    this.error.set(null);

    this.api.coachChat({ message: text, history }).subscribe({
      next: (res) => {
        this.messages.update((prev) => [
          ...prev,
          {
            role: 'model',
            content: res.reply,
            proposedRoutine: res.proposedRoutine
          }
        ]);
        this.sending.set(false);
      },
      error: (err) => {
        this.error.set(err?.error?.error ?? 'Could not reach Coach. Please try again.');
        this.sending.set(false);
      }
    });
  }

  saveProposedRoutine(msg: UiChatMessage, draft: ProposedRoutineDto): void {
    msg.savingRoutine = true;
    this.error.set(null);

    this.api
      .createRoutine({
        name: draft.name,
        notes: draft.notes,
        exercises: draft.exercises.map((ex) => ({
          exerciseId: ex.exerciseId,
          targetSets: ex.targetSets,
          targetReps: ex.targetReps,
          targetWeight: ex.targetWeight,
          targetSec: ex.targetSec,
          notes: ex.notes
        }))
      })
      .subscribe({
        next: (created) => {
          msg.savingRoutine = false;
          msg.savedRoutineId = created.id;
        },
        error: (err) => {
          msg.savingRoutine = false;
          this.error.set(err?.error?.error ?? 'Failed to save routine.');
        }
      });
  }
}
