import android.content.Context;
import android.os.Build;
import android.security.KeyStoreException;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyPermanentlyInvalidatedException;
import com.game.net.DeviceSecretStore;
import java.io.File;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.file.Files;
import java.security.AlgorithmParameters;
import java.security.InvalidKeyException;
import java.security.Key;
import java.security.KeyStoreSpi;
import java.security.Provider;
import java.security.SecureRandom;
import java.security.Security;
import java.security.UnrecoverableKeyException;
import java.security.cert.Certificate;
import java.security.spec.AlgorithmParameterSpec;
import java.util.Collections;
import java.util.Date;
import java.util.Enumeration;
import java.util.HashMap;
import java.util.Map;
import javax.crypto.Cipher;
import javax.crypto.CipherSpi;
import javax.crypto.KeyGeneratorSpi;
import javax.crypto.SecretKey;
import javax.crypto.spec.SecretKeySpec;

/**
 * Runs the app's own DeviceSecretStore, unchanged, on a stand-in for Android's key store. Each line it prints is "name=answer".
 * PhoneStorageTests knows what they must be. Whether real phones throw what is thrown here, only they can show.
 */
public final class PhoneRun {
    private static final Map<String, Key> KEYS = new HashMap<>();
    private static UnrecoverableKeyException atKey;
    private static InvalidKeyException atCipher;
    private static RuntimeException atStore;

    public static void main(String[] arguments) throws Exception {
        Security.addProvider(new Phone());
        Context phone = new Context();
        Context.folder = Files.createTempDirectory(new File(arguments[0]).toPath(), "phone").toFile();
        File file = new File(Context.folder, "device-secret");

        say("empty", DeviceSecretStore.read(phone));
        say("save", DeviceSecretStore.save(phone, "AAEC", false));
        say("read", DeviceSecretStore.read(phone));
        say("save again", DeviceSecretStore.save(phone, "AwQF", false));
        say("read again", DeviceSecretStore.read(phone));

        // Android 13 and newer: the cause says what it is.
        say("passing", cipher(new InvalidKeyException("x", new KeyStoreException(true, false, false))));
        say("locked", cipher(new InvalidKeyException("x", new KeyStoreException(false, true, false))));
        say("key service ill", cipher(new InvalidKeyException("x", new KeyStoreException(false, false, true))));
        say("broken", cipher(new InvalidKeyException("x", new KeyStoreException(false, false, false))));
        say("no reason", cipher(new InvalidKeyException("x")));
        say("invalidated", cipher(new KeyPermanentlyInvalidatedException()));
        say("busy at the key", key(new KeyStoreException(true, false, true)));
        say("broken at the key", key(new KeyStoreException(false, false, false)));
        say("no reason at the key", key(null));
        atStore = new IllegalStateException();
        say("no store", DeviceSecretStore.read(phone));
        atStore = null;

        // Older ones have the class too, but not for us: it must not be asked.
        Build.VERSION.SDK_INT = 32;
        say("broken, Android 12", cipher(new InvalidKeyException("x", new KeyStoreException(false, false, false))));
        Build.VERSION.SDK_INT = 34;
        say("fine again", DeviceSecretStore.read(phone));

        byte[] whole = Files.readAllBytes(file.toPath());
        byte[] changed = whole.clone();
        changed[changed.length - 1] ^= 1;
        Files.write(file.toPath(), changed);
        say("changed file", DeviceSecretStore.read(phone));
        Files.write(file.toPath(), new byte[] {0, 9, 1});
        say("cut file", DeviceSecretStore.read(phone));
        Files.write(file.toPath(), whole);
        Map<String, Key> before = new HashMap<>(KEYS);
        KEYS.clear();
        say("no key", DeviceSecretStore.read(phone));
        KEYS.putAll(before);

        Thread.sleep(5); // the name of a key has the time in it
        say("replace", DeviceSecretStore.save(phone, "AwQF", true));
        say("read the new one", DeviceSecretStore.read(phone));
        say("the old one is kept", "" + java.util.Arrays.equals(whole, Files.readAllBytes(new File(Context.folder, "device-secret.old").toPath())));
        say("keys", "" + KEYS.size());

        // The new file never takes the place of the old one before it was read back.
        Thread.sleep(5);
        atKey = new UnrecoverableKeyException("x");
        say("a new one that does not open", DeviceSecretStore.save(phone, "BQYH", true));
        atKey = null;
        say("the one before is whole", DeviceSecretStore.read(phone));
        // KeyRing.Write with DeviceAccount.MostAside accounts, each with the longest name.
        String all = java.util.Base64.getEncoder().encodeToString(new byte[2400]);
        say("all keys of a phone", DeviceSecretStore.save(phone, all, true));
        say("read all", "" + ("found:" + all).equals(DeviceSecretStore.read(phone)));
        say("set aside", DeviceSecretStore.setAside(phone));
        say("nothing there", DeviceSecretStore.read(phone));
        say("kept under its own name", "" + Context.folder.list((folder, name) -> name.startsWith("device-secret.unreadable-")).length);
        say("set aside nothing", DeviceSecretStore.setAside(phone));
    }

    private static String cipher(InvalidKeyException problem) {
        atCipher = problem;
        String answer = DeviceSecretStore.read(new Context());
        atCipher = null;
        return answer;
    }

    private static String key(Throwable cause) {
        atKey = new UnrecoverableKeyException("x");
        if (cause != null) atKey.initCause(cause);
        String answer = DeviceSecretStore.read(new Context());
        atKey = null;
        return answer;
    }

    private static void say(String name, String answer) { System.out.println(name + "=" + answer); }

    /** Shows nothing of itself, like a key in the Keystore. So only the cipher below can use it. */
    private static final class HiddenKey implements SecretKey {
        final byte[] bytes = new byte[32];

        HiddenKey() { new SecureRandom().nextBytes(bytes); }

        @Override public String getAlgorithm() { return "AES"; }

        @Override public String getFormat() { return null; }

        @Override public byte[] getEncoded() { return null; }
    }

    public static final class Phone extends Provider {
        public Phone() {
            super("AndroidKeyStore", "1", "stand-in");
            put("KeyStore.AndroidKeyStore", Store.class.getName());
            put("KeyGenerator.AES", Maker.class.getName());
            put("Cipher.AES/GCM/NoPadding", Lock.class.getName());
            put("Cipher.AES/GCM/NoPadding SupportedKeyClasses", HiddenKey.class.getName());
        }
    }

    public static final class Maker extends KeyGeneratorSpi {
        private String alias;

        @Override protected void engineInit(SecureRandom random) {}

        @Override protected void engineInit(int bits, SecureRandom random) {}

        @Override protected void engineInit(AlgorithmParameterSpec spec, SecureRandom random) { alias = ((KeyGenParameterSpec) spec).alias; }

        @Override protected SecretKey engineGenerateKey() {
            HiddenKey key = new HiddenKey();
            KEYS.put(alias, key);
            return key;
        }
    }

    public static final class Lock extends CipherSpi {
        private final Cipher real;

        public Lock() throws Exception { real = Cipher.getInstance("AES/GCM/NoPadding", "SunJCE"); }

        private static Key open(Key key) throws InvalidKeyException {
            if (atCipher != null) throw atCipher;
            return new SecretKeySpec(((HiddenKey) key).bytes, "AES");
        }

        @Override protected void engineInit(int mode, Key key, SecureRandom random) throws InvalidKeyException { real.init(mode, open(key), random); }

        @Override protected void engineInit(int mode, Key key, AlgorithmParameterSpec spec, SecureRandom random) throws InvalidKeyException, java.security.InvalidAlgorithmParameterException {
            real.init(mode, open(key), spec, random);
        }

        @Override protected void engineInit(int mode, Key key, AlgorithmParameters parameters, SecureRandom random) { throw new UnsupportedOperationException(); }

        @Override protected byte[] engineDoFinal(byte[] in, int at, int length) throws javax.crypto.IllegalBlockSizeException, javax.crypto.BadPaddingException {
            return real.doFinal(in, at, length);
        }

        @Override protected byte[] engineGetIV() { return real.getIV(); }

        @Override protected void engineSetMode(String mode) {}

        @Override protected void engineSetPadding(String padding) {}

        @Override protected int engineGetBlockSize() { return real.getBlockSize(); }

        @Override protected int engineGetOutputSize(int length) { return real.getOutputSize(length); }

        @Override protected AlgorithmParameters engineGetParameters() { return real.getParameters(); }

        @Override protected byte[] engineUpdate(byte[] in, int at, int length) { return real.update(in, at, length); }

        @Override protected int engineUpdate(byte[] in, int at, int length, byte[] out, int to) { throw new UnsupportedOperationException(); }

        @Override protected int engineDoFinal(byte[] in, int at, int length, byte[] out, int to) { throw new UnsupportedOperationException(); }
    }

    public static final class Store extends KeyStoreSpi {
        @Override public Key engineGetKey(String alias, char[] password) throws UnrecoverableKeyException {
            if (atKey != null) throw atKey;
            return KEYS.get(alias);
        }

        @Override public void engineLoad(InputStream stream, char[] password) { if (atStore != null) throw atStore; }

        @Override public Certificate[] engineGetCertificateChain(String alias) { return null; }

        @Override public Certificate engineGetCertificate(String alias) { return null; }

        @Override public Date engineGetCreationDate(String alias) { return null; }

        @Override public void engineSetKeyEntry(String alias, Key key, char[] password, Certificate[] chain) {}

        @Override public void engineSetKeyEntry(String alias, byte[] key, Certificate[] chain) {}

        @Override public void engineSetCertificateEntry(String alias, Certificate certificate) {}

        @Override public void engineDeleteEntry(String alias) {}

        @Override public Enumeration<String> engineAliases() { return Collections.emptyEnumeration(); }

        @Override public boolean engineContainsAlias(String alias) { return KEYS.containsKey(alias); }

        @Override public int engineSize() { return KEYS.size(); }

        @Override public boolean engineIsKeyEntry(String alias) { return KEYS.containsKey(alias); }

        @Override public boolean engineIsCertificateEntry(String alias) { return false; }

        @Override public String engineGetCertificateAlias(Certificate certificate) { return null; }

        @Override public void engineStore(OutputStream stream, char[] password) {}
    }
}
