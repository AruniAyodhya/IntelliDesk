import React from "react";
import { BrowserRouter, Navigate, Outlet, Route, Routes, useLocation } from "react-router-dom";
import { Loader2 } from "lucide-react";
import { useAuth } from "../context/AuthContext";
import { AppLayout } from "../components/Layout/AppLayout";
import { Login } from "../pages/Auth/Login";
import { EmployeeDashboard } from "../pages/Employee/Dashboard";
import { CreateTicket } from "../pages/Employee/CreateTicket";
import { EmployeeTicketDetail } from "../pages/Employee/TicketDetail";
import { SupportQueue } from "../pages/Support/Queue";
import { TicketWorkspace } from "../pages/Support/TicketWorkspace";
import { ReportsDashboard } from "../pages/Admin/Reports";
import { KBManager } from "../pages/Admin/KBManager";
import { UsersManagement } from "../pages/Admin/Users";
import { AutonomySettings } from "../pages/Admin/AutonomySettings";
import { Profile } from "../pages/Profile/Profile";

export const PrivateRoute: React.FC = () => {
  const { user, isLoading } = useAuth();
  const location = useLocation();

  if (isLoading) {
    return (
      <div className="min-h-screen bg-canvas flex items-center justify-center">
        <Loader2 className="w-6 h-6 animate-spin text-brand-primary" />
      </div>
    );
  }

  if (!user) {
    return <Navigate to="/login" state={{ from: location }} replace />;
  }

  return <Outlet />;
};

export const RoleRoute: React.FC<{ allowedRoles: string[] }> = ({ allowedRoles }) => {
  const { user } = useAuth();

  if (!user) {
    return <Navigate to="/login" replace />;
  }

  const hasAccess = allowedRoles.some(
    (r) => r.toLowerCase() === user.role.toLowerCase()
  );

  if (!hasAccess) {
    return <Navigate to="/tickets" replace />;
  }

  return <Outlet />;
};

const RoleTicketHome: React.FC = () => {
  const { user } = useAuth();
  const isSupportOrAdmin = user?.role === "IT_Support" || user?.role === "Admin";
  return isSupportOrAdmin ? <SupportQueue /> : <EmployeeDashboard />;
};

const RoleTicketDetail: React.FC = () => {
  const { user } = useAuth();
  const isSupportOrAdmin = user?.role === "IT_Support" || user?.role === "Admin";
  return isSupportOrAdmin ? <TicketWorkspace /> : <EmployeeTicketDetail />;
};

export const AppRoutes: React.FC = () => {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/login" element={<Login />} />

        <Route element={<PrivateRoute />}>
          <Route element={<AppLayout />}>
            <Route path="/" element={<Navigate to="/tickets" replace />} />
            <Route path="/tickets" element={<RoleTicketHome />} />
            <Route path="/tickets/new" element={<CreateTicket />} />
            <Route path="/tickets/:id" element={<RoleTicketDetail />} />
            <Route path="/profile" element={<Profile />} />

            <Route element={<RoleRoute allowedRoles={["IT_Support", "Admin"]} />}>
              <Route path="/knowledge" element={<KBManager />} />
              <Route path="/knowledge-base" element={<KBManager />} />
              <Route path="/reports" element={<ReportsDashboard />} />
            </Route>

            <Route element={<RoleRoute allowedRoles={["Admin"]} />}>
              <Route path="/admin" element={<UsersManagement />} />
              <Route path="/admin/autonomy" element={<AutonomySettings />} />
            </Route>
          </Route>
        </Route>

        <Route path="*" element={<Navigate to="/tickets" replace />} />
      </Routes>
    </BrowserRouter>
  );
};
