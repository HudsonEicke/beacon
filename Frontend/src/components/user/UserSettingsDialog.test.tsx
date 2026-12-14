import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import UserSettingsDialog from './UserSettingsDialog';
import { renderWithProviders } from '@/test/renderWithProviders';
import { makeDetailedUser } from '@/test/factories';

describe('UserSettingsDialog', () =>
{
    it('shows the Beacon version, which is dev outside a release build', () =>
    {
        renderWithProviders(<UserSettingsDialog user={makeDetailedUser()} open onOpenChange={() => undefined} />);

        expect(screen.getByText('Beacon dev')).toBeInTheDocument();
    });
});
