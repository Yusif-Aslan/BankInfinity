import { UserRole, UserStatus } from './enums';

export interface UserDto {
  id: string;
  fullName: string;
  email: string;
  role: UserRole;
  status: UserStatus;
  createdAtUtc: string;
}
