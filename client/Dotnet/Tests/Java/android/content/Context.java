package android.content;

/** A stand-in of our own, like all in this folder: only what HandOverActivity.java asks for. How the real Android takes it shows only on a phone. */
public class Context {
    public static java.io.File privateFolder;

    public java.io.File getNoBackupFilesDir() { return privateFolder; }
    public ContentResolver getContentResolver() { return new ContentResolver(); }
    public Context getApplicationContext() { return this; }
}
