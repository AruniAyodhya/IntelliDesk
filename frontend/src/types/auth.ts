export type UserRole = "Employee" | "IT_Support" | "Admin";

export interface AuthUser {
  userId: number;
  employeeNo?: string;
  fullName: string;
  email: string;
  role: UserRole | string;
  token: string;
  profilePictureUrl?: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  token: string;
  userId: number;
  employeeNo: string;
  fullName: string;
  email: string;
  role: string;
  profilePictureUrl?: string | null;
}
