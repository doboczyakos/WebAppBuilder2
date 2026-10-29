import { inject } from '@angular/core';
import { HttpRequest, HttpErrorResponse, HttpHandlerFn, HttpInterceptorFn } from '@angular/common/http';
import { throwError } from 'rxjs';
import { catchError, switchMap } from 'rxjs/operators';
import { AuthService } from './auth.service';
import { Dialog } from '@angular/cdk/dialog';
import { LoginComponent } from './login/login.component';

export const AuthInterceptor: HttpInterceptorFn = (request: HttpRequest<unknown>, next: HttpHandlerFn) => {
    const authService = inject(AuthService);
    const dialog = inject(Dialog);

    return next(withToken(request)).pipe(
        catchError((error: HttpErrorResponse) => {
            if (error.status !== 401 || request.url.endsWith('/Authenticate')) {
                return throwError(() => error);
            }
            const login = dialog.openDialogs.find(ref => ref.componentInstance instanceof LoginComponent)
                ?? dialog.open(LoginComponent, { panelClass: 'login-dialog' });
            return login.closed.pipe(
                switchMap(user => user ? next(withToken(request)) : throwError(() => error))
            );
        })
    );

    function withToken(request: HttpRequest<unknown>) {
        const token = authService.loggedInUser?.token;
        return token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
    }
}
