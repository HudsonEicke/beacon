import { Outlet, Navigate } from 'react-router-dom';
import { useAuth } from '@/hooks/useAuth';

const GuestRoute = () =>
{
    const { session } = useAuth();

    if (session === 'checking')
    {
        return null;
    }

    return session === 'authenticated' ? <Navigate to="/channels/@me" /> : <Outlet />;
};

export default GuestRoute;
