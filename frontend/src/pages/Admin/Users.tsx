import React, { useCallback, useEffect, useState } from "react";
import {
  AlertCircle,
  CheckCircle2,
  Edit2,
  Loader2,
  Plus,
  UserCheck,
  UserX,
} from "lucide-react";
import axios from "axios";
import apiClient from "../../api/apiClient";
import { useAuth } from "../../context/AuthContext";

interface AdminUser {
  userId: number;
  employeeNo: string;
  fullName: string;
  email: string;
  roleId: number;
  roleName: string;
  departmentId: number;
  departmentName: string;
  isActive: boolean;
  createdAt: string;
}

interface DepartmentItem {
  departmentId: number;
  name: string;
  isActive: boolean;
}

const ROLES = [
  { roleId: 1, name: "Employee" },
  { roleId: 2, name: "IT_Support" },
  { roleId: 3, name: "Admin" },
];

export const UsersManagement: React.FC = () => {
  const { user: currentUser } = useAuth();
  const [users, setUsers] = useState<AdminUser[]>([]);
  const [departments, setDepartments] = useState<DepartmentItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [modalError, setModalError] = useState<string | null>(null);
  const [bannerMsg, setBannerMsg] = useState<string | null>(null);

  // Modal state
  const [modalOpen, setModalOpen] = useState(false);
  const [editingUser, setEditingUser] = useState<AdminUser | null>(null);
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [roleId, setRoleId] = useState(1);
  const [departmentId, setDepartmentId] = useState(1);
  const [saving, setSaving] = useState(false);

  // Deactivate confirmation modal & status toggling
  const [deactivateTarget, setDeactivateTarget] = useState<AdminUser | null>(null);
  const [togglingUserId, setTogglingUserId] = useState<number | null>(null);

  const fetchData = useCallback(async () => {
    setLoading(true);
    try {
      const [usersRes, deptRes] = await Promise.all([
        apiClient.get<AdminUser[]>("/admin/users"),
        apiClient.get<DepartmentItem[]>("/admin/departments"),
      ]);
      setUsers(usersRes.data);
      setDepartments(deptRes.data.filter((d) => d.isActive));
      setError(null);
    } catch {
      setError("Unable to load users and departments.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchData();
  }, [fetchData]);

  const openCreateModal = () => {
    setEditingUser(null);
    setModalError(null);
    setFullName("");
    setEmail("");
    setPassword("");
    setRoleId(1);
    setDepartmentId(departments[0]?.departmentId ?? 1);
    setModalOpen(true);
  };

  const openEditModal = (u: AdminUser) => {
    setEditingUser(u);
    setModalError(null);
    setFullName(u.fullName);
    setEmail(u.email);
    setPassword("");
    setRoleId(u.roleId);
    setDepartmentId(u.departmentId);
    setModalOpen(true);
  };

  const handleSaveUser = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    setError(null);
    setModalError(null);

    try {
      if (editingUser) {
        await apiClient.patch(`/admin/users/${editingUser.userId}`, {
          fullName: fullName.trim(),
          email: email.trim(),
          password: password.trim() || undefined,
          roleId,
          departmentId,
        });
        setBannerMsg(`Updated user ${email}.`);
      } else {
        await apiClient.post("/admin/users", {
          fullName: fullName.trim(),
          email: email.trim(),
          password,
          roleId,
          departmentId,
        });
        setBannerMsg(`Created user ${email}.`);
      }

      setModalOpen(false);
      setTimeout(() => setBannerMsg(null), 3000);
      await fetchData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const data = err.response?.data as
          | { message?: string; title?: string; errors?: Record<string, string[]> }
          | undefined;
        const firstValidationError = data?.errors
          ? Object.values(data.errors).flat()[0]
          : undefined;
        const msg =
          data?.message ||
          firstValidationError ||
          data?.title ||
          "Failed to save user.";
        setModalError(msg);
      } else {
        setModalError("Failed to save user.");
      }
    } finally {
      setSaving(false);
    }
  };

  const handleToggleUserStatus = async (u: AdminUser, isActive: boolean) => {
    setError(null);
    setTogglingUserId(u.userId);
    try {
      await apiClient.patch(`/admin/users/${u.userId}/status`, { isActive });
      setBannerMsg(`${isActive ? "Activated" : "Deactivated"} user ${u.email}.`);
      setDeactivateTarget(null);
      setTimeout(() => setBannerMsg(null), 3000);
      await fetchData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || `Failed to ${isActive ? "activate" : "deactivate"} user.`);
      }
    } finally {
      setTogglingUserId(null);
    }
  };

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      {/* Page Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-[#1E3A8A]">User &amp; Role Management</h1>
          <p className="mt-1 text-sm text-slate-500">
            Manage employee accounts, IT support roles, departments, and account status.
          </p>
        </div>

        <button
          type="button"
          onClick={openCreateModal}
          className="inline-flex items-center gap-2 rounded-lg bg-brand-primary px-4 py-2.5 text-sm font-semibold text-white shadow-sm hover:bg-brand-hover shrink-0"
        >
          <Plus className="w-4 h-4" />
          <span>Add User</span>
        </button>
      </div>

      {error && (
        <div className="flex items-start gap-2 rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-700">
          <AlertCircle className="w-4 h-4 mt-0.5 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {bannerMsg && (
        <div className="flex items-start gap-2 rounded-lg border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-700">
          <CheckCircle2 className="w-4 h-4 mt-0.5 shrink-0" />
          <span>{bannerMsg}</span>
        </div>
      )}

      {/* Users Table */}
      <div className="bg-surface border border-slate-200 rounded-xl shadow-sm overflow-hidden">
        {loading ? (
          <div className="p-12 flex items-center justify-center text-slate-500 gap-2 text-sm">
            <Loader2 className="w-5 h-5 animate-spin text-brand-primary" />
            <span>Loading users...</span>
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wider text-slate-500">
                <tr>
                  <th className="px-5 py-3.5 text-left">Emp No</th>
                  <th className="px-5 py-3.5 text-left">Full Name</th>
                  <th className="px-5 py-3.5 text-left">Email</th>
                  <th className="px-5 py-3.5 text-left">Role</th>
                  <th className="px-5 py-3.5 text-left">Department</th>
                  <th className="px-5 py-3.5 text-left">Status</th>
                  <th className="px-5 py-3.5 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 bg-white">
                {users.map((u) => (
                  <tr key={u.userId} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-5 py-3.5 align-middle font-mono text-xs text-slate-600">{u.employeeNo}</td>
                    <td className="px-5 py-3.5 align-middle font-medium text-slate-900">{u.fullName}</td>
                    <td className="px-5 py-3.5 align-middle text-xs text-slate-600">{u.email}</td>
                    <td className="px-5 py-3.5 align-middle text-xs font-medium text-brand-navy">
                      {u.roleName.replace("_", " ")}
                    </td>
                    <td className="px-5 py-3.5 align-middle text-xs text-slate-600">{u.departmentName}</td>
                    <td className="px-5 py-3.5 align-middle">
                      <span
                        className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium border ${
                          u.isActive
                            ? "bg-emerald-50 text-emerald-700 border-emerald-200"
                            : "bg-slate-100 text-slate-500 border-slate-200"
                        }`}
                      >
                        {u.isActive ? "Active" : "Inactive"}
                      </span>
                    </td>
                    <td className="px-5 py-3.5 align-middle text-right whitespace-nowrap">
                      <div className="inline-flex items-center justify-end gap-2">
                        <button
                          type="button"
                          onClick={() => openEditModal(u)}
                          className="inline-flex items-center gap-1 rounded-md border border-slate-200 px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-50"
                        >
                          <Edit2 className="w-3 h-3" />
                          <span>Edit</span>
                        </button>
                        {u.isActive ? (
                          u.userId === currentUser?.userId ? (
                            <button
                              type="button"
                              disabled
                              title="You cannot deactivate your own account"
                              className="inline-flex items-center gap-1 rounded-md border border-slate-200 bg-slate-50 px-2.5 py-1 text-xs font-medium text-slate-400 cursor-not-allowed"
                            >
                              <UserX className="w-3 h-3" />
                              <span>Deactivate</span>
                            </button>
                          ) : (
                            <button
                              type="button"
                              disabled={togglingUserId === u.userId}
                              onClick={() => setDeactivateTarget(u)}
                              className="inline-flex items-center gap-1 rounded-md border border-red-200 px-2.5 py-1 text-xs font-medium text-red-600 hover:bg-red-50 disabled:opacity-60"
                            >
                              <UserX className="w-3 h-3" />
                              <span>Deactivate</span>
                            </button>
                          )
                        ) : (
                          <button
                            type="button"
                            disabled={togglingUserId === u.userId}
                            onClick={() => handleToggleUserStatus(u, true)}
                            className="inline-flex items-center gap-1 rounded-md border border-emerald-200 bg-emerald-50 px-2.5 py-1 text-xs font-semibold text-emerald-700 hover:bg-emerald-100 disabled:opacity-60"
                          >
                            {togglingUserId === u.userId ? (
                              <Loader2 className="w-3 h-3 animate-spin" />
                            ) : (
                              <UserCheck className="w-3 h-3" />
                            )}
                            <span>Activate</span>
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Create/Edit User Modal */}
      {modalOpen && (
        <div className="fixed inset-0 z-50 bg-slate-900/40 flex items-center justify-center p-4">
          <div className="bg-surface border border-slate-200 rounded-xl shadow-xl max-w-md w-full p-6">
            <h2 className="text-lg font-bold text-brand-navy mb-4">
              {editingUser ? "Edit User" : "Add New User"}
            </h2>
            {modalError && (
              <div className="mb-3 flex items-start gap-2 rounded-lg border border-red-200 bg-red-50 p-2.5 text-xs text-red-700">
                <AlertCircle className="w-4 h-4 mt-0.5 shrink-0" />
                <span>{modalError}</span>
              </div>
            )}
            <form onSubmit={handleSaveUser} className="space-y-3.5">
              {!editingUser && (
                <div className="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-xs text-slate-600">
                  Employee No will be auto-generated sequentially (e.g., <span className="font-mono font-semibold text-brand-navy">EMP-004</span>).
                </div>
              )}
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">Full Name</label>
                <input
                  type="text"
                  required
                  value={fullName}
                  onChange={(e) => setFullName(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">Email</label>
                <input
                  type="email"
                  required
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">
                  {editingUser ? "New Password (leave blank to keep)" : "Password"}
                </label>
                <input
                  type="password"
                  required={!editingUser}
                  minLength={8}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">Role</label>
                  <select
                    value={roleId}
                    onChange={(e) => setRoleId(Number(e.target.value))}
                    className="w-full rounded-lg border border-slate-300 px-2.5 py-2 text-sm"
                  >
                    {ROLES.map((r) => (
                      <option key={r.roleId} value={r.roleId}>
                        {r.name.replace("_", " ")}
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">Department</label>
                  <select
                    value={departmentId}
                    onChange={(e) => setDepartmentId(Number(e.target.value))}
                    className="w-full rounded-lg border border-slate-300 px-2.5 py-2 text-sm"
                  >
                    {departments.map((d) => (
                      <option key={d.departmentId} value={d.departmentId}>
                        {d.name}
                      </option>
                    ))}
                  </select>
                </div>
              </div>
              <div className="flex justify-end gap-2 pt-3">
                <button
                  type="button"
                  onClick={() => setModalOpen(false)}
                  className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="rounded-lg bg-brand-primary px-4 py-2 text-sm font-semibold text-white hover:bg-brand-hover disabled:opacity-60"
                >
                  {saving ? "Saving..." : editingUser ? "Update User" : "Create User"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Deactivate Confirmation Modal */}
      {deactivateTarget && (
        <div className="fixed inset-0 z-50 bg-slate-900/40 flex items-center justify-center p-4">
          <div className="bg-surface border border-slate-200 rounded-xl shadow-xl max-w-sm w-full p-6">
            <h2 className="text-lg font-bold text-brand-navy">Deactivate User?</h2>
            <p className="mt-2 text-sm text-slate-600">
              Are you sure you want to deactivate <strong>{deactivateTarget.fullName}</strong> ({deactivateTarget.email})? They will no longer be able to sign in until reactivated.
            </p>
            <div className="mt-5 flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setDeactivateTarget(null)}
                disabled={togglingUserId === deactivateTarget.userId}
                className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
              >
                Cancel
              </button>
              <button
                type="button"
                onClick={() => handleToggleUserStatus(deactivateTarget, false)}
                disabled={togglingUserId === deactivateTarget.userId}
                className="inline-flex items-center gap-1.5 rounded-lg bg-red-600 px-4 py-2 text-sm font-semibold text-white hover:bg-red-700 disabled:opacity-60"
              >
                {togglingUserId === deactivateTarget.userId ? (
                  <Loader2 className="w-4 h-4 animate-spin" />
                ) : (
                  <UserX className="w-4 h-4" />
                )}
                <span>Confirm Deactivate</span>
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
