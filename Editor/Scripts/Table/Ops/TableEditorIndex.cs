namespace Framework.Editor
{
    /// <summary>编辑器行列从 0 起，表格键从 1 起。</summary>
    public static class TableEditorIndex
    {
        public static int ToKey(int index)
        {
            return index + 1;
        }

        public static int ToIndex(int key)
        {
            return key - 1;
        }
    }
}
