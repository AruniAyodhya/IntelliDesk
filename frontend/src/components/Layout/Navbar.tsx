import React, { useEffect, useRef, useState } from "react";
import { NavLink, useNavigate } from "react-router-dom";
import {
  Bell,
  BookOpen,
  ChevronDown,
  LayoutList,
  LogOut,
  PieChart,
  Settings,
  Shield,
  User as UserIcon,
} from "lucide-react";
import apiClient, { resolveAssetUrl } from "../../api/apiClient";
import { useAuth } from "../../context/AuthContext";

interface NotificationItem {
  notificationId: number;
  ticketId: number | null;
  type: string;
  message: string;
  isRead: boolean;
  createdAt: string;
}

export const Navbar: React.FC = () => {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  const [notifications, setNotifications] = useState<NotificationItem[]>([]);
  const [notifOpen, setNotifOpen] = useState(false);
  const [profileOpen, setProfileOpen] = useState(false);
  const [avatarLoadError, setAvatarLoadError] = useState(false);

  const notifRef = useRef<HTMLDivElement>(null);
  const profileRef = useRef<HTMLDivElement>(null);

  const role = user?.role ?? "";
  const isSupportOrAdmin = role === "IT_Support" || role === "Admin";
  const isAdmin = role === "Admin";

  useEffect(() => {
    setAvatarLoadError(false);
  }, [user?.profilePictureUrl]);

  useEffect(() => {
    if (!user) return;
    let active = true;

    apiClient
      .get<NotificationItem[]>("/notifications")
      .then((res) => {
        if (active) setNotifications(res.data);
      })
      .catch(() => {
        // Silently ignore if backend is offline during UI-only preview
      });

    return () => {
      active = false;
    };
  }, [user]);

  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (notifRef.current && !notifRef.current.contains(event.target as Node)) {
        setNotifOpen(false);
      }
      if (profileRef.current && !profileRef.current.contains(event.target as Node)) {
        setProfileOpen(false);
      }
    };
    document.addEventListener("mousedown", handleClickOutside);
    return () => document.removeEventListener("mousedown", handleClickOutside);
  }, []);

  const unreadCount = notifications.filter((n) => !n.isRead).length;

  const handleMarkAsRead = async (id: number, ticketId: number | null) => {
    try {
      await apiClient.patch(`/notifications/${id}/read`);
      setNotifications((prev) =>
        prev.map((n) => (n.notificationId === id ? { ...n, isRead: true } : n))
      );
    } catch {
      // ignore
    }
    setNotifOpen(false);
    if (ticketId) {
      navigate(`/tickets/${ticketId}`);
    }
  };

  const handleLogout = () => {
    logout();
    navigate("/login", { replace: true });
  };

  const getInitials = (name: string) => {
    const parts = name.trim().split(/\s+/);
    if (parts.length >= 2) {
      return `${parts[0][0]}${parts[1][0]}`.toUpperCase();
    }
    return name.slice(0, 2).toUpperCase();
  };

  const navLinkClass = ({ isActive }: { isActive: boolean }) =>
    `inline-flex items-center gap-1.5 px-3 py-2 text-sm font-medium rounded-lg transition-colors ${
      isActive
        ? "bg-blue-50 text-brand-primary"
        : "text-slate-600 hover:text-brand-navy hover:bg-slate-50"
    }`;

  return (
    <header className="sticky top-0 z-30 bg-surface border-b border-slate-200">
      <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
        <div className="flex h-16 items-center justify-between gap-4">
          {/* Brand Logo */}
          <div className="flex items-center gap-6">
            <NavLink to="/tickets" className="flex items-center gap-2.5 shrink-0">
              <img
                src="/logo.png"
                alt="IntelliDesk"
                className="h-9 w-9 rounded-lg object-contain"
              />
              <div className="flex items-baseline gap-2">
                <span className="text-base font-bold tracking-tight text-brand-navy">
                  INTELLIDESK
                </span>
                <span className="hidden sm:inline text-slate-300 font-light">|</span>
                <span className="hidden sm:inline text-xs font-semibold text-brand-primary tracking-wide">
                  AI-Powered ITSM
                </span>
              </div>
            </NavLink>

            {/* Role-based Nav Links */}
            <nav className="hidden md:flex items-center gap-1">
              <NavLink to="/tickets" className={navLinkClass}>
                <LayoutList className="w-4 h-4" />
                <span>Ticket Queue</span>
              </NavLink>

              {isSupportOrAdmin && (
                <NavLink to="/knowledge" className={navLinkClass}>
                  <BookOpen className="w-4 h-4" />
                  <span>Knowledge Base</span>
                </NavLink>
              )}

              {isSupportOrAdmin && (
                <NavLink to="/reports" className={navLinkClass}>
                  <PieChart className="w-4 h-4" />
                  <span>Reports</span>
                </NavLink>
              )}

              {isAdmin && (
                <>
                  <NavLink to="/admin" end className={navLinkClass}>
                    <Settings className="w-4 h-4" />
                    <span>Admin Settings</span>
                  </NavLink>
                  <NavLink to="/admin/autonomy" className={navLinkClass}>
                    <Shield className="w-4 h-4" />
                    <span>AI Autonomy</span>
                  </NavLink>
                </>
              )}
            </nav>
          </div>

          {/* Right Controls: Notification Bell + Profile Dropdown */}
          <div className="flex items-center gap-3">
            {/* Notification Bell */}
            <div className="relative" ref={notifRef}>
              <button
                type="button"
                onClick={() => setNotifOpen((prev) => !prev)}
                aria-label="Notifications"
                className="relative flex h-9 w-9 items-center justify-center rounded-lg border border-slate-200 bg-white text-slate-600 hover:bg-slate-50 hover:text-brand-navy transition-colors"
              >
                <Bell className="w-4 h-4" />
                {unreadCount > 0 && (
                  <span className="absolute -top-1 -right-1 flex h-4 min-w-[1rem] items-center justify-center rounded-full bg-brand-primary px-1 text-[10px] font-bold text-white">
                    {unreadCount > 9 ? "9+" : unreadCount}
                  </span>
                )}
              </button>

              {notifOpen && (
                <div className="absolute right-0 mt-2 w-80 rounded-xl border border-slate-200 bg-surface shadow-lg py-2 z-50">
                  <div className="px-4 py-2 border-b border-slate-100 flex items-center justify-between">
                    <span className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                      Notifications
                    </span>
                    {unreadCount > 0 && (
                      <span className="text-xs font-medium text-brand-primary">
                        {unreadCount} unread
                      </span>
                    )}
                  </div>
                  <div className="max-h-72 overflow-y-auto divide-y divide-slate-100">
                    {notifications.length === 0 ? (
                      <p className="px-4 py-6 text-center text-xs text-slate-500">
                        No notifications yet.
                      </p>
                    ) : (
                      notifications.slice(0, 8).map((n) => (
                        <button
                          key={n.notificationId}
                          type="button"
                          onClick={() => handleMarkAsRead(n.notificationId, n.ticketId)}
                          className={`w-full text-left px-4 py-3 hover:bg-slate-50 transition-colors ${
                            !n.isRead ? "bg-blue-50/40" : ""
                          }`}
                        >
                          <p className="text-xs text-slate-800 leading-snug">{n.message}</p>
                          <span className="mt-1 block text-[11px] text-slate-400">
                            {new Date(n.createdAt).toLocaleString()}
                          </span>
                        </button>
                      ))
                    )}
                  </div>
                </div>
              )}
            </div>

            {/* User Profile Avatar Dropdown */}
            {user && (
              <div className="relative" ref={profileRef}>
                <button
                  type="button"
                  onClick={() => setProfileOpen((prev) => !prev)}
                  className="flex items-center gap-2.5 rounded-lg border border-slate-200 bg-white pl-2 pr-2.5 py-1.5 hover:bg-slate-50 transition-colors"
                >
                  {resolveAssetUrl(user.profilePictureUrl) && !avatarLoadError ? (
                    <img
                      src={resolveAssetUrl(user.profilePictureUrl)!}
                      alt={user.fullName}
                      onError={() => setAvatarLoadError(true)}
                      className="h-7 w-7 rounded-full object-cover border border-slate-200"
                    />
                  ) : (
                    <div className="flex h-7 w-7 items-center justify-center rounded-full bg-brand-navy text-xs font-semibold text-white">
                      {getInitials(user.fullName)}
                    </div>
                  )}
                  <div className="hidden sm:flex flex-col items-start text-left">
                    <span className="text-xs font-semibold text-slate-800 leading-tight">
                      {user.fullName}
                    </span>
                    <span className="text-[11px] text-slate-500 leading-tight">
                      {user.role.replace("_", " ")}
                    </span>
                  </div>
                  <ChevronDown className="w-3.5 h-3.5 text-slate-400" />
                </button>

                {profileOpen && (
                  <div className="absolute right-0 mt-2 w-56 rounded-xl border border-slate-200 bg-surface shadow-lg py-1.5 z-50">
                    <div className="px-4 py-2.5 border-b border-slate-100">
                      <p className="text-sm font-semibold text-slate-900 truncate">
                        {user.fullName}
                      </p>
                      <p className="text-xs text-slate-500 truncate">{user.email}</p>
                    </div>
                    <button
                      type="button"
                      onClick={() => {
                        setProfileOpen(false);
                        navigate("/profile");
                      }}
                      className="w-full flex items-center gap-2 px-4 py-2 text-left text-sm text-slate-700 hover:bg-slate-50 transition-colors"
                    >
                      <UserIcon className="w-4 h-4 text-slate-500" />
                      <span>My Profile</span>
                    </button>
                    <button
                      type="button"
                      onClick={handleLogout}
                      className="w-full flex items-center gap-2 px-4 py-2 text-left text-sm text-red-600 hover:bg-red-50 transition-colors"
                    >
                      <LogOut className="w-4 h-4" />
                      <span>Sign Out</span>
                    </button>
                  </div>
                )}
              </div>
            )}
          </div>
        </div>
      </div>
    </header>
  );
};
