using Core.Data;
using UnityEngine;

namespace Core.Presentation
{
    /// <summary>
    /// Tracks progression through the 6-chapter campaign scaffold (zero per-frame GC).
    /// Supports unlocking any chapter's keystone clue via any of its 3 Rule-of-Three paths.
    /// </summary>
    public sealed class ChapterTracker : MonoBehaviour
    {
        private readonly bool[] _chapterClueUnlocked = new bool[StoryChapterCatalog.ChapterCount];
        private readonly byte[] _clueUnlockPathMask = new byte[StoryChapterCatalog.ChapterCount];
        private int _currentChapter;

        public int CurrentChapter => _currentChapter;

        public int UnlockedClueCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _chapterClueUnlocked.Length; i++)
                {
                    if (_chapterClueUnlocked[i]) count++;
                }
                return count;
            }
        }

        public bool IsChapterClueUnlocked(int chapterIdx)
        {
            if (chapterIdx < 0 || chapterIdx >= _chapterClueUnlocked.Length) return false;
            return _chapterClueUnlocked[chapterIdx];
        }

        public bool UnlockClue(int chapterIdx, ClueAccessPath path)
        {
            if (chapterIdx < 0 || chapterIdx >= _chapterClueUnlocked.Length) return false;
            byte bit = (byte)(1 << (int)path);
            bool newlyUnlocked = !_chapterClueUnlocked[chapterIdx];
            _chapterClueUnlocked[chapterIdx] = true;
            _clueUnlockPathMask[chapterIdx] |= bit;
            return newlyUnlocked;
        }

        public bool TryAdvanceChapter()
        {
            if (_currentChapter >= StoryChapterCatalog.ChapterCount - 1) return false;
            if (!_chapterClueUnlocked[_currentChapter]) return false;
            _currentChapter++;
            return true;
        }

        public void ExportState(out int ch, out int clueMask)
        {
            ch = _currentChapter;
            int mask = 0;
            for (int i = 0; i < _clueUnlockPathMask.Length; i++)
            {
                mask |= (_clueUnlockPathMask[i] & 0x7) << (i * 4);
            }
            clueMask = mask;
        }

        public void ImportState(int ch, int clueMask)
        {
            _currentChapter = Mathf.Clamp(ch, 0, StoryChapterCatalog.ChapterCount - 1);
            for (int i = 0; i < _clueUnlockPathMask.Length; i++)
            {
                byte mask = (byte)((clueMask >> (i * 4)) & 0x7);
                _clueUnlockPathMask[i] = mask;
                _chapterClueUnlocked[i] = mask != 0;
            }
        }

        public StoryChapterDef GetActiveChapterDef()
        {
            return StoryChapterCatalog.GetChapter(_currentChapter);
        }
    }
}
