import React, { useEffect, useRef, useState } from "react";
import {
  AlertCircle,
  Camera,
  CheckCircle2,
  KeyRound,
  Loader2,
  Lock,
  Save,
} from "lucide-react";
import axios from "axios";
import apiClient, { resolveAssetUrl } from "../../api/apiClient";
import { useAuth } from "../../context/AuthContext";

interface ProfileData {
  userId: number;
  employeeNo: string;
  fullName: string;
  email: string;
  role: string;
  departmentName: string;
  profilePictureUrl: string | null;
}

const MAX_AVATAR_BYTES = 2 * 1024 * 1024; // 2 MB
const ALLOWED_AVATAR_EXTS = [".jpg", ".jpeg", ".png", ".webp"];

export const Profile: React.FC = () => {
  const { updateUser } = useAuth();
  const fileInputRef = useRef<HTMLInputElement>(null);

  const [profile, setProfile] = useState<ProfileData | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [successMsg, setSuccessMsg] = useState<string | null>(null);

  // Account Details form
  const [fullName, setFullName] = useState("");
  const [savingProfile, setSavingProfile] = useState(false);
  const [uploadingAvatar, setUploadingAvatar] = useState(false);
  const [avatarLoadError, setAvatarLoadError] = useState(false);

  // Change Password form
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [savingPassword, setSavingPassword] = useState(false);

  useEffect(() => {
    let active = true;
    setLoading(true);
    apiClient
      .get<ProfileData>("/profile")
      .then((res) => {
        if (!active) return;
        setProfile(res.data);
        setFullName(res.data.fullName);
        updateUser({
          fullName: res.data.fullName,
          employeeNo: res.data.employeeNo,
          profilePictureUrl: res.data.profilePictureUrl,
        });
        setError(null);
      })
      .catch(() => {
        if (active) setError("Unable to load your profile.");
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [updateUser]);

  useEffect(() => {
    setAvatarLoadError(false);
  }, [profile?.profilePictureUrl]);

  const showToast = (msg: string) => {
    setSuccessMsg(msg);
    setTimeout(() => setSuccessMsg(null), 3500);
  };

  const getInitials = (name: string) => {
    const parts = name.trim().split(/\s+/);
    if (parts.length >= 2) return `${parts[0][0]}${parts[1][0]}`.toUpperCase();
    return name.slice(0, 2).toUpperCase();
  };

  const handleAvatarSelected = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = "";
    if (!file) return;

    setError(null);
    const ext = file.name.slice(file.name.lastIndexOf(".")).toLowerCase();
    if (!ALLOWED_AVATAR_EXTS.includes(ext)) {
      setError("Invalid image format. Allowed: .jpg, .jpeg, .png, .webp.");
      return;
    }
    if (file.size > MAX_AVATAR_BYTES) {
      setError("Profile photo must not exceed 2 MB.");
      return;
    }

    setUploadingAvatar(true);
    try {
      const formData = new FormData();
      formData.append("file", file);
      const { data } = await apiClient.post<{ profilePictureUrl: string }>(
        "/profile/avatar",
        formData,
        { headers: { "Content-Type": "multipart/form-data" } }
      );
      setProfile((prev) =>
        prev ? { ...prev, profilePictureUrl: data.profilePictureUrl } : prev
      );
      updateUser({ profilePictureUrl: data.profilePictureUrl });
      showToast("Profile photo updated.");
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to upload profile photo.");
      } else {
        setError("Failed to upload profile photo.");
      }
    } finally {
      setUploadingAvatar(false);
    }
  };

  const handleSaveDetails = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!fullName.trim()) {
      setError("Full name is required.");
      return;
    }

    setSavingProfile(true);
    setError(null);
    try {
      const { data } = await apiClient.put<ProfileData>("/profile", {
        fullName: fullName.trim(),
      });
      setProfile(data);
      setFullName(data.fullName);
      updateUser({ fullName: data.fullName });
      showToast("Profile details updated.");
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to update profile.");
      }
    } finally {
      setSavingProfile(false);
    }
  };

  const handleChangePassword = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    if (!currentPassword) {
      setError("Current password is required.");
      return;
    }
    if (newPassword.length < 8) {
      setError("New password must be at least 8 characters long.");
      return;
    }
    if (newPassword !== confirmPassword) {
      setError("New password and confirmation do not match.");
      return;
    }

    setSavingPassword(true);
    try {
      await apiClient.put<ProfileData>("/profile", {
        fullName: (profile?.fullName || fullName).trim(),
        currentPassword,
        newPassword,
      });
      setCurrentPassword("");
      setNewPassword("");
      setConfirmPassword("");
      showToast("Password changed successfully.");
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to change password.");
      }
    } finally {
      setSavingPassword(false);
    }
  };

  if (loading) {
    return (
      <div className="py-16 flex items-center justify-center text-slate-500 gap-2 text-sm">
        <Loader2 className="w-5 h-5 animate-spin text-brand-primary" />
        <span>Loading your profile...</span>
      </div>
    );
  }

  if (!profile) {
    return (
      <div className="rounded-xl border border-red-200 bg-red-50 p-6 text-sm text-red-700">
        {error || "Profile unavailable."}
      </div>
    );
  }

  const avatarSrc = resolveAssetUrl(profile.profilePictureUrl);

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      {/* Page Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-[#1E3A8A]">My Profile</h1>
          <p className="mt-1 text-sm text-slate-500">
            Manage your display name, profile photo, and account password. Enterprise identity fields are managed by IT Administration.
          </p>
        </div>
      </div>

      {error && (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-lg border border-red-200 bg-red-50 p-3.5 text-sm text-red-700"
        >
          <AlertCircle className="w-4 h-4 mt-0.5 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {successMsg && (
        <div className="flex items-start gap-2.5 rounded-lg border border-emerald-200 bg-emerald-50 p-3.5 text-sm text-emerald-700">
          <CheckCircle2 className="w-4 h-4 mt-0.5 shrink-0" />
          <span>{successMsg}</span>
        </div>
      )}

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        {/* Avatar Card */}
        <section className="lg:col-span-4 lg:sticky lg:top-24 bg-surface border border-slate-200 rounded-xl p-6 shadow-sm flex flex-col items-center text-center">
          <div className="relative">
            {avatarSrc && !avatarLoadError ? (
              <img
                src={avatarSrc}
                alt={profile.fullName}
                onError={() => setAvatarLoadError(true)}
                className="h-28 w-28 rounded-full object-cover border-2 border-slate-200 shadow-sm"
              />
            ) : (
              <div className="flex h-28 w-28 items-center justify-center rounded-full bg-brand-navy text-2xl font-bold text-white shadow-sm">
                {getInitials(profile.fullName)}
              </div>
            )}
          </div>

          <h2 className="mt-4 text-base font-bold text-brand-navy">{profile.fullName}</h2>
          <p className="text-xs text-slate-500">{profile.role.replace("_", " ")}</p>

          <div className="mt-2 flex items-center gap-2">
            <span className="inline-flex items-center rounded-full border border-slate-200 bg-slate-50 px-2.5 py-0.5 font-mono text-[11px] font-medium text-slate-600">
              {profile.employeeNo}
            </span>
            <span className="inline-flex items-center gap-1 rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700">
              <span className="h-1.5 w-1.5 rounded-full bg-emerald-500" />
              Active Account
            </span>
          </div>

          <input
            ref={fileInputRef}
            type="file"
            accept=".jpg,.jpeg,.png,.webp"
            onChange={handleAvatarSelected}
            className="hidden"
          />

          <button
            type="button"
            disabled={uploadingAvatar}
            onClick={() => fileInputRef.current?.click()}
            className="mt-5 w-full inline-flex items-center justify-center gap-2 rounded-lg border border-slate-300 bg-white px-4 py-2.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-60 transition-colors"
          >
            {uploadingAvatar ? (
              <Loader2 className="w-4 h-4 animate-spin text-brand-primary" />
            ) : (
              <Camera className="w-4 h-4 text-brand-primary" />
            )}
            <span>{uploadingAvatar ? "Uploading..." : "Change Photo"}</span>
          </button>
          <p className="mt-2 text-[11px] text-slate-400">
            JPG, PNG or WebP · Max 2 MB
          </p>

          <div className="mt-5 w-full border-t border-slate-100 pt-4 text-left space-y-1.5 text-xs text-slate-500">
            <div className="flex items-center justify-between">
              <span>Department</span>
              <span className="font-medium text-slate-700">{profile.departmentName}</span>
            </div>
            <div className="flex items-center justify-between">
              <span>Email</span>
              <span className="font-medium text-slate-700 truncate max-w-[180px]">{profile.email}</span>
            </div>
          </div>
        </section>

        {/* Right Column: Account Details & Change Password */}
        <div className="lg:col-span-8 space-y-6">
          {/* Account Details Form */}
          <section className="bg-surface border border-slate-200 rounded-xl p-6 shadow-sm">
            <h2 className="text-base font-semibold text-brand-navy mb-4">Account Details</h2>

            <form onSubmit={handleSaveDetails} className="space-y-4">
              <div>
                <label htmlFor="profile-full-name" className="block text-xs font-semibold text-slate-700 mb-1.5">
                  Full Name
                </label>
                <input
                  id="profile-full-name"
                  type="text"
                  required
                  maxLength={150}
                  value={fullName}
                  onChange={(e) => setFullName(e.target.value)}
                  className="w-full h-10 rounded-lg border border-slate-300 bg-white px-3.5 text-sm text-slate-900 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
                />
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div>
                  <label className="flex items-center gap-1.5 text-xs font-medium text-slate-500 mb-1.5">
                    <Lock className="w-3 h-3" />
                    <span>Employee No</span>
                  </label>
                  <input
                    type="text"
                    value={profile.employeeNo}
                    disabled
                    readOnly
                    className="w-full h-10 rounded-lg border border-slate-200 bg-slate-50 px-3.5 text-sm text-slate-500 cursor-not-allowed"
                  />
                </div>

                <div>
                  <label className="flex items-center gap-1.5 text-xs font-medium text-slate-500 mb-1.5">
                    <Lock className="w-3 h-3" />
                    <span>Work Email</span>
                  </label>
                  <input
                    type="email"
                    value={profile.email}
                    disabled
                    readOnly
                    className="w-full h-10 rounded-lg border border-slate-200 bg-slate-50 px-3.5 text-sm text-slate-500 cursor-not-allowed"
                  />
                </div>

                <div>
                  <label className="flex items-center gap-1.5 text-xs font-medium text-slate-500 mb-1.5">
                    <Lock className="w-3 h-3" />
                    <span>Role</span>
                  </label>
                  <input
                    type="text"
                    value={profile.role.replace("_", " ")}
                    disabled
                    readOnly
                    className="w-full h-10 rounded-lg border border-slate-200 bg-slate-50 px-3.5 text-sm text-slate-500 cursor-not-allowed"
                  />
                </div>

                <div>
                  <label className="flex items-center gap-1.5 text-xs font-medium text-slate-500 mb-1.5">
                    <Lock className="w-3 h-3" />
                    <span>Department</span>
                  </label>
                  <input
                    type="text"
                    value={profile.departmentName}
                    disabled
                    readOnly
                    className="w-full h-10 rounded-lg border border-slate-200 bg-slate-50 px-3.5 text-sm text-slate-500 cursor-not-allowed"
                  />
                </div>
              </div>

              <div className="border-t border-slate-100 pt-4 mt-6 flex justify-end">
                <button
                  type="submit"
                  disabled={savingProfile}
                  className="inline-flex items-center gap-2 rounded-lg bg-brand-primary px-4 py-2 text-sm font-semibold text-white shadow-sm hover:bg-brand-hover disabled:opacity-60 transition-colors"
                >
                  {savingProfile ? (
                    <Loader2 className="w-4 h-4 animate-spin" />
                  ) : (
                    <Save className="w-4 h-4" />
                  )}
                  <span>Save Changes</span>
                </button>
              </div>
            </form>
          </section>

          {/* Change Password Card */}
          <section className="bg-surface border border-slate-200 rounded-xl p-6 shadow-sm">
            <div className="flex items-center gap-2 mb-4">
              <KeyRound className="w-4 h-4 text-brand-primary" />
              <h2 className="text-base font-semibold text-brand-navy">Change Password</h2>
            </div>

            <form onSubmit={handleChangePassword} className="space-y-4">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                  Current Password
                </label>
                <input
                  type="password"
                  required
                  value={currentPassword}
                  onChange={(e) => setCurrentPassword(e.target.value)}
                  className="w-full h-10 rounded-lg border border-slate-300 bg-white px-3.5 text-sm text-slate-900 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
                />
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                    New Password
                  </label>
                  <input
                    type="password"
                    required
                    minLength={8}
                    value={newPassword}
                    onChange={(e) => setNewPassword(e.target.value)}
                    placeholder="Minimum 8 characters"
                    className="w-full h-10 rounded-lg border border-slate-300 bg-white px-3.5 text-sm text-slate-900 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1.5">
                    Confirm New Password
                  </label>
                  <input
                    type="password"
                    required
                    minLength={8}
                    value={confirmPassword}
                    onChange={(e) => setConfirmPassword(e.target.value)}
                    className="w-full h-10 rounded-lg border border-slate-300 bg-white px-3.5 text-sm text-slate-900 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
                  />
                </div>
              </div>

              <div className="border-t border-slate-100 pt-4 mt-6 flex justify-end">
                <button
                  type="submit"
                  disabled={savingPassword}
                  className="inline-flex items-center gap-2 rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-60 transition-colors"
                >
                  {savingPassword ? (
                    <Loader2 className="w-4 h-4 animate-spin text-brand-primary" />
                  ) : (
                    <KeyRound className="w-4 h-4 text-brand-primary" />
                  )}
                  <span>Update Password</span>
                </button>
              </div>
            </form>
          </section>
        </div>
      </div>
    </div>
  );
};
