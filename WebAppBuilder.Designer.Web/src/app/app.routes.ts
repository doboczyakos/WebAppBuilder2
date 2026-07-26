import { Routes } from '@angular/router';

import { FormDesignerComponent } from './form-designer/form-designer.component';
import { authGuard } from './auth.guard';
import { LoginComponent } from './login/login.component';

export const routes: Routes = [
  { path: '', component: FormDesignerComponent, canActivate: [authGuard] },
  { path: 'login', component: LoginComponent },

  // otherwise redirect to home
  { path: '**', redirectTo: '' }
];
