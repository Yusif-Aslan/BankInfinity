import { HttpInterceptorFn } from '@angular/common/http';

// Cookie auth requires every request to carry credentials — global so no call site can forget it.
export const credentialsInterceptor: HttpInterceptorFn = (req, next) => {
  return next(req.clone({ withCredentials: true }));
};
