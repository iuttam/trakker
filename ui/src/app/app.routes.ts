import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards/auth.guard';
import { LoginComponent } from './features/login/login.component';
import { HomeComponent } from './features/home/home.component';
import { RoutinesListComponent } from './features/routines/routines-list.component';
import { RoutineEditorComponent } from './features/routines/routine-editor.component';
import { LiveWorkoutComponent } from './features/workout/live-workout.component';
import { SessionDetailComponent } from './features/history/session-detail.component';
import { ExerciseCatalogComponent } from './features/exercises/exercise-catalog.component';
import { ProfileComponent } from './features/profile/profile.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent, canActivate: [guestGuard] },
  { path: '', component: HomeComponent, canActivate: [authGuard] },
  { path: 'routines', component: RoutinesListComponent, canActivate: [authGuard] },
  { path: 'routines/new', component: RoutineEditorComponent, canActivate: [authGuard] },
  { path: 'routines/:id/edit', component: RoutineEditorComponent, canActivate: [authGuard] },
  { path: 'workout/:id', component: LiveWorkoutComponent, canActivate: [authGuard] },
  { path: 'history/:id', component: SessionDetailComponent, canActivate: [authGuard] },
  { path: 'exercises', component: ExerciseCatalogComponent, canActivate: [authGuard] },
  { path: 'profile', component: ProfileComponent, canActivate: [authGuard] },
  { path: '**', redirectTo: '' }
];
