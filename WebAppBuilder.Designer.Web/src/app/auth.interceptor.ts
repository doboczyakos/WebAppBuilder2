import { inject } from '@angular/core';
import { HttpRequest, HttpErrorResponse, HttpHandlerFn, HttpInterceptorFn } from '@angular/common/http';
import { throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { AuthService } from './auth.service';
import { Dialog } from '@angular/cdk/dialog';
import { LoginComponent } from './login/login.component';

export const AuthInterceptor: HttpInterceptorFn = (request: HttpRequest<unknown>, next: HttpHandlerFn) => {
    const authService = inject(AuthService);
    const dialog = inject(Dialog);

    if (authService.loggedInUser?.token) {
        request = request.clone({
            setHeaders: {
                Authorization: `Bearer ${authService.loggedInUser.token}`
            }
        });
    }

    return next(request).pipe(
        catchError((error: HttpErrorResponse) => {
            if (error.status === 401) {
                dialog.open(LoginComponent, { panelClass: 'login-dialog' });
            }
            return throwError(() => new Error(error.message));
        })
    );
}
