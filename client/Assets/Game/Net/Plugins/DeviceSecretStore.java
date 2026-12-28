package com.game.net;

import android.content.Context;
import android.os.Build;
import android.security.KeyStoreException;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyPermanentlyInvalidatedException;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import java.io.ByteArrayInputStream;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.security.GeneralSecurityException;
import java.security.Key;
import java.security.KeyStore;
import javax.crypto.AEADBadTagException;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.spec.GCMParameterSpec;

/**
 * The device secret, locked with a key that never leaves the Android Keystore. Called from Net/Phone/KeystoreSecretStore.cs.
 * Our own code after developer.android.com/privacy-and-security/keystore. The locked file lies in getNoBackupFilesDir, because a
 * backup would take it to a phone without the key. Deleting the app deletes both.
 *
 * Nothing is thrown at the caller. The answers are in Net/Logic/NativeAnswers.cs. When in doubt: "later".
 */
public final class DeviceSecretStore {
    private static final String STORE = "AndroidKeyStore";
    private static final String FILE = "device-secret";
    private static final int TAG_BITS = 128;
    private static final int LONGEST = 8192;

    private DeviceSecretStore() {}

    public static synchronized String read(Context context) {
        try {
            File file = new File(context.getNoBackupFilesDir(), FILE);
            return file.exists() ? open(file) : "none";
        } catch (RuntimeException e) {
            return "later:" + e.getClass().getSimpleName();
        }
    }

    private static String open(File file) {
        try {
            String alias;
            byte[] iv;
            byte[] locked;
            try (DataInputStream in = new DataInputStream(new ByteArrayInputStream(bytesOf(file)))) {
                alias = in.readUTF();
                iv = part(in);
                locked = part(in);
            } catch (BrokenFile | java.io.EOFException | java.io.UTFDataFormatException e) {
                return "lost:broken file";
            }
            Key key = store().getKey(alias, null);
            if (key == null) return "lost:no key";
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.DECRYPT_MODE, key, new GCMParameterSpec(TAG_BITS, iv));
            return "found:" + Base64.encodeToString(cipher.doFinal(locked), Base64.NO_WRAP);
        } catch (AEADBadTagException e) {
            return "lost:" + e.getClass().getSimpleName();
        } catch (IOException | GeneralSecurityException | RuntimeException e) {
            return (isGone(e) ? "lost:" : "later:") + e.getClass().getSimpleName();
        }
    }

    /**
     * True only when Android itself says that the key will never work again. Android 13 and newer say it in the cause: not passing,
     * not a question of the lock screen, not a fault of the whole key service. Older ones throw a plain exception for a broken key
     * and for a busy service alike. Then it is "later", and after some tries the player may decide (StartFlow.GiveUp).
     */
    private static boolean isGone(Throwable problem) {
        for (Throwable at = problem; at != null; at = at.getCause()) {
            if (at instanceof KeyPermanentlyInvalidatedException) return true;
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU && at instanceof KeyStoreException) {
                KeyStoreException said = (KeyStoreException) at;
                return !said.isTransientFailure() && !said.requiresUserAuthentication() && !said.isSystemError();
            }
        }
        return false;
    }

    /**
     * Null when it is saved. Without replace a file that is there already stays. With it the new file takes its place in one step (rename of POSIX), and only
     * after it was read back: so wherever the app ends, one of the two is there and whole.
     */
    public static synchronized String save(Context context, String secret, boolean replace) {
        try {
            File file = new File(context.getNoBackupFilesDir(), FILE);
            if (file.exists() && !replace) return "there is one already";

            // A key of its own for each secret: the one before stays, should it ever be readable again.
            String alias = FILE + "-" + System.currentTimeMillis();
            KeyGenerator maker = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, STORE);
            // Not bound to the lock screen: changing the PIN or the fingerprint would destroy such a key.
            maker.init(new KeyGenParameterSpec.Builder(alias, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                    .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                    .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                    .setKeySize(256)
                    .build());
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.ENCRYPT_MODE, maker.generateKey());
            byte[] locked = cipher.doFinal(Base64.decode(secret, Base64.NO_WRAP));

            // Under another name first: what has the right name is whole.
            File fresh = new File(file.getPath() + ".new");
            try (FileOutputStream stream = new FileOutputStream(fresh); DataOutputStream out = new DataOutputStream(stream)) {
                out.writeUTF(alias);
                out.writeInt(cipher.getIV().length);
                out.write(cipher.getIV());
                out.writeInt(locked.length);
                out.write(locked);
                out.flush();
                stream.getFD().sync();
            }
            if (!open(fresh).equals("found:" + secret)) return "it cannot be read back";
            if (file.exists()) {
                // The one before, should its key ever be readable again. Nobody waits for it.
                try (FileOutputStream old = new FileOutputStream(file.getPath() + ".old")) {
                    old.write(bytesOf(file));
                } catch (IOException e) {
                    // then without it
                }
            }
            return fresh.renameTo(file) ? null : "could not name the file";
        } catch (IOException | GeneralSecurityException | RuntimeException e) {
            return e.getClass().getSimpleName();
        }
    }

    /** A file that cannot be read gets another name and stays. Null also when there was none. */
    public static synchronized String setAside(Context context) {
        try {
            File file = new File(context.getNoBackupFilesDir(), FILE);
            File aside = new File(file.getPath() + ".unreadable-" + System.currentTimeMillis());
            return !file.exists() || file.renameTo(aside) ? null : "could not name the old file";
        } catch (RuntimeException e) {
            return e.getClass().getSimpleName();
        }
    }

    private static KeyStore store() throws GeneralSecurityException, IOException {
        KeyStore store = KeyStore.getInstance(STORE);
        store.load(null);
        return store;
    }

    private static byte[] bytesOf(File file) throws IOException {
        if (file.length() > LONGEST) throw new BrokenFile();
        byte[] bytes = new byte[(int) file.length()];
        try (DataInputStream in = new DataInputStream(new FileInputStream(file))) {
            in.readFully(bytes);
        }
        return bytes;
    }

    private static byte[] part(DataInputStream in) throws IOException {
        int length = in.readInt();
        if (length < 0 || length > LONGEST) throw new BrokenFile();
        byte[] bytes = new byte[length];
        in.readFully(bytes);
        return bytes;
    }

    private static final class BrokenFile extends IOException {}
}
