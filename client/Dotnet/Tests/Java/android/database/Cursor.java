package android.database;

public final class Cursor implements AutoCloseable {
    private final long size;

    public Cursor(long size) { this.size = size; }
    public boolean moveToFirst() { return true; }
    public boolean isNull(int column) { return false; }
    public long getLong(int column) { return size; }
    @Override public void close() {}
}
