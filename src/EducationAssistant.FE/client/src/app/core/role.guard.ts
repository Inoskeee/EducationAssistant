import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from './auth.service';

export const teacherOnlyGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (auth.isTeacher()) return true;
  // Students are sent back to their lab list.
  return router.createUrlTree(['/labs']);
};
