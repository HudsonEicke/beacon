import { Outlet, Navigate } from 'react-router-dom';
import { useAuth } from '@/hooks/useAuth';

// renders nothing while the startup refresh is still checking the session, which is usually one quick request
const ProtectedRoute = () =>
{
    const { session } = useAuth();

    if (session === 'checking')
    {
        return null;
    }

    return session === 'authenticated' ? <Outlet /> : <Navigate to="/login" />;
};

export default ProtectedRoute;
