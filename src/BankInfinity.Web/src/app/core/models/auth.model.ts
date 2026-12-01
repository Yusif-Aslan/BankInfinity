import { UserRole } from './enums';

export interface CsrfTokenResponse {
  token: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

// login + refresh both return this shape; tokens are cookie-only, never in the body
export interface AuthSessionResponse {
  userId: string;
  role: UserRole;
}

export interface RegisterUserRequest {
  fullName: string;
  email: string;
  password: string;
  acceptTerms: boolean;
}

export interface RegisterUserResultDto {
  userId: string;
  email: string;
}

export interface VerifyEmailRequest {
  token: string;
}

export interface ForgotPasswordRequest {
  email: string;
}

export interface ResetPasswordRequest {
  token: string;
  newPassword: string;
}
