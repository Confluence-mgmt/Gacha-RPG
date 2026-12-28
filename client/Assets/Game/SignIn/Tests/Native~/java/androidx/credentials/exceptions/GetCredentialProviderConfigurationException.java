// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package androidx.credentials.exceptions;

@SuppressWarnings("serial")
public final class GetCredentialProviderConfigurationException extends GetCredentialException {
    public GetCredentialProviderConfigurationException(CharSequence message) {
        super(message);
    }
}
