package android.security;

/** The three answers that DeviceSecretStore reads. Public in Android since 13. */
public class KeyStoreException extends Exception {
    private final boolean passing;
    private final boolean lock;
    private final boolean system;

    public KeyStoreException(boolean passing, boolean lock, boolean system) {
        this.passing = passing;
        this.lock = lock;
        this.system = system;
    }

    public boolean isTransientFailure() { return passing; }

    public boolean requiresUserAuthentication() { return lock; }

    public boolean isSystemError() { return system; }
}
