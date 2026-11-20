import { AbstractControl, ValidationErrors } from '@angular/forms';

export interface PasswordRequirement {
  key: string;
  label: string;
  met: boolean;
}

// Mirrors the backend FluentValidation rule: min 12 chars, upper, lower, digit.
export function evaluatePassword(password: string): PasswordRequirement[] {
  return [
    { key: 'minLength', label: 'At least 12 characters', met: password.length >= 12 },
    { key: 'upper', label: 'One uppercase letter', met: /[A-Z]/.test(password) },
    { key: 'lower', label: 'One lowercase letter', met: /[a-z]/.test(password) },
    { key: 'digit', label: 'One number', met: /\d/.test(password) },
  ];
}

export function passwordStrengthValidator(control: AbstractControl): ValidationErrors | null {
  const value = (control.value as string) ?? '';
  const requirements = evaluatePassword(value);
  return requirements.every((requirement) => requirement.met) ? null : { passwordStrength: true };
}
