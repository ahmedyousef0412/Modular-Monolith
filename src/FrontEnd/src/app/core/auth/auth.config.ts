import { InjectionToken } from "@angular/core";

// Root-provided default so AuthFacade resolves without explicit registration;
// override by providing AUTH_ROUTES (e.g. via authRoutesProvider) in app config.
export const AUTH_ROUTES = new InjectionToken<AuthRoutes>('AUTH_ROUTES', {
    providedIn: 'root',
    factory: () => DEFAULT_AUTH_ROUTES,
});

export interface AuthRoutes {
    login: string;
    register: string;
    home: string;
}

export const DEFAULT_AUTH_ROUTES: AuthRoutes = {
    login: '/login',
    register: '/register',
    home: '/',
};

export const authRoutesProvider = {
    provide: AUTH_ROUTES,
    useValue: DEFAULT_AUTH_ROUTES,
};