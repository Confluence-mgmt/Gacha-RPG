package android.app;

import android.content.Context;
import android.content.Intent;
import android.os.Bundle;
import java.util.concurrent.LinkedBlockingQueue;

/** What it is told lands in fields, and the test plays Android: it calls onCreate, onActivityResult and onDestroy. */
public class Activity extends Context {
    public static final int RESULT_OK = -1;
    public static final int RESULT_CANCELED = 0;

    /** What waits for the thread of the windows. */
    public static final LinkedBlockingQueue<Runnable> Main = new LinkedBlockingQueue<>();
    public static Intent started;
    public Intent asked;
    public Intent intent;
    private boolean finishing;

    public Intent getIntent() { return intent; }
    public void startActivity(Intent what) { started = what; }
    public void startActivityForResult(Intent what, int request) { asked = what; }
    public void finishActivity(int request) {}
    public void finish() { finishing = true; }
    public boolean isFinishing() { return finishing; }
    public final void runOnUiThread(Runnable act) { Main.add(act); }
    protected void onCreate(Bundle before) {}
    protected void onActivityResult(int request, int result, Intent data) {}
    protected void onSaveInstanceState(Bundle to) {}
    protected void onDestroy() {}
}
