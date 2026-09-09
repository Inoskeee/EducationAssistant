import { Routes } from '@angular/router';
import { LoginComponent } from './features/login/login.component';
import { HomeComponent } from './features/home/home.component';
import { HomeIndexComponent } from './features/home/home-index.component';
import { LabsComponent } from './features/labs/labs.component';
import { TeacherLabCreateComponent } from './features/labs/teacher-lab-create.component';
import { TeacherLabRubricComponent } from './features/labs/teacher-lab-rubric.component';
import { AnalyticsComponent } from './features/analytics/analytics.component';

import { authGuard, guestOnlyGuard } from './core/auth.guard';
import { teacherOnlyGuard } from './core/role.guard';

export const appRoutes: Routes = [
  { path: 'login', component: LoginComponent, canActivate: [guestOnlyGuard] },

  {
    path: '',
    component: HomeComponent,
    canActivate: [authGuard],
    children: [
      { path: '', component: HomeIndexComponent },
      { path: 'labs', component: LabsComponent },
      { path: 'labs/create', component: TeacherLabCreateComponent, canActivate: [teacherOnlyGuard] },
      { path: 'labs/edit/:id', component: TeacherLabCreateComponent, canActivate: [teacherOnlyGuard] },
      { path: 'labs/:id/rubric', component: TeacherLabRubricComponent, canActivate: [teacherOnlyGuard] },
      { path: 'analytics', component: AnalyticsComponent }
    ]
  },

  { path: '**', redirectTo: '' }
];
