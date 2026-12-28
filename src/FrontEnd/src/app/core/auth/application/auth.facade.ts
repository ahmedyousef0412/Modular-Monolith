import { Inject, Injectable } from "@angular/core";
import { AuthApi } from "../infrastructure/auth.api";
import { TokenStorage } from "../infrastructure/token.storage";
import { ForgotPasswordCommand, LoginCommand, RefreshTokenCommand, RegisterCommand, ResetPasswordCommand, RevokeTokenCommand } from "./auth.commands";
import { switchMap, tap } from "rxjs";
import { authState } from "./auth.state";
import { Router } from "@angular/router";
import { Observable } from "rxjs";
import { AUTH_ROUTES, AuthRoutes } from "../auth.config";


@Injectable({ providedIn: 'root' })
export class AuthFacade {

    readonly user = authState.user;
    readonly session = authState.session;
    readonly isAuthenticated = authState.isAuthenticated;

    constructor(
        private api: AuthApi,
        private tokenStorage: TokenStorage,
        private router: Router,
        @Inject(AUTH_ROUTES) private routes: AuthRoutes
    ) { }


    login(command: LoginCommand) {
        return this.api.login(command).pipe(
            tap(session => {
                this.tokenStorage.save(session.accessToken);
                authState.setSession(session);
            })
        );
    }


    register(command: RegisterCommand) {
        return this.api.register(command).pipe(
            switchMap(() => this.login({
                email: command.email,
                password: command.password,
                rememberMe: false
            }))
        );
    }

    forgotPassword(command: ForgotPasswordCommand) {
        return this.api.forgotPassword(command);
    }

    resetPassword(command: ResetPasswordCommand) {
        return this.api.resetPassword(command);
    }

    revokeToken(command: RevokeTokenCommand) {
        return this.api.revokeToken(command);
    }

    refreshToken(command: RefreshTokenCommand) {
        return this.api.refreshToken(command).pipe(
            tap(() => {
                const token = this.tokenStorage.get();
                if (token) {
                    const decodedRaw = this.tokenStorage.decodeToken(token);
                    const expirationDate = decodedRaw?.exp
                        ? new Date(decodedRaw.exp * 1000)
                        : new Date(Date.now() + 3600 * 1000);

                    const user = this.mapJwtToUser(decodedRaw);
                    authState.setSession({
                        accessToken: token,
                        user,
                        expiresAt: expirationDate
                    });
                }
            })
        );
    }

    logout(): Observable<void> {
        return this.api.logout().pipe(
            tap({
                next: () => this.handleLocalLogout(),
                error: () => this.handleLocalLogout()
            })
        );
    }

    private handleLocalLogout() {
        this.tokenStorage.clear();
        authState.clearSession();
        this.router.navigate([this.routes.login]);
    }

    private mapJwtToUser(decoded: any): any {
        if (!decoded) return null;
        return {
            id: decoded.sub,
            email: decoded.email,
            displayName: decoded.displayName || decoded.name || decoded.email,
            roles: decoded.roles || [],
        };
    }
}