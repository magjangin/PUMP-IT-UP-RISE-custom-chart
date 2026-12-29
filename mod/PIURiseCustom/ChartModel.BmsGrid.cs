using System;
using System.Buffers;
using System.Collections.Generic;

namespace PIURiseCustom
{
    internal static partial class ChartModel
    {
        /// <summary>행 × 레인 글자판('.' 빈칸, 'X' 단타, 'M' 롱 시작, 'H' 롱 중간, 'W' 롱 끝). 대형 BMS의 LOH 할당·Gen2 GC를 피하려고 배열을 빌려 쓴다.</summary>
        private sealed class BmsGrid : IDisposable
        {
            private readonly int _rows, _lanes;
            private readonly string _emptyRow; // 빈 행은 문자열 하나를 같이 쓴다(차트 대부분이 빈 행이라 문자열 할당이 크게 준다)
            private char[] _cells;

            public BmsGrid(int rows, int lanes)
            {
                _rows = rows;
                _lanes = lanes;
                _emptyRow = new string('.', lanes);
                _cells = ArrayPool<char>.Shared.Rent(rows * lanes);
                Array.Fill(_cells, '.', 0, rows * lanes);
            }

            public int Rows => _rows;
            public int Lanes => _lanes;

            public void Dispose()
            {
                if (_cells == null) return;
                ArrayPool<char>.Shared.Return(_cells);
                _cells = null;
            }

            public void Tap(int row, int lane)
            {
                ref char cell = ref _cells[row * _lanes + lane];
                if (cell == '.') cell = 'X';
            }

            public void Hold(int lane, int start, int end)
            {
                if (end <= start)
                {
                    Tap(start, lane);
                    return;
                }
                // 앞 롱노트가 끝난 자리에서 바로 이어지면 끝 표시를 남긴다
                if (_cells[start * _lanes + lane] != 'W')
                    _cells[start * _lanes + lane] = 'M';
                for (int r = start + 1; r < end; r++)
                    _cells[r * _lanes + lane] = 'H';
                _cells[end * _lanes + lane] = 'W';
            }

            public string RowText(int row)
            {
                int off = row * _lanes;
                for (int c = 0; c < _lanes; c++)
                    if (_cells[off + c] != '.') return new string(_cells, off, _lanes);
                return _emptyRow;
            }

            public ChartBlock ToBlock(float bpm, int split, float delayMs, int startRow, int endRow)
            {
                var block = new ChartBlock { Bpm = bpm, DelayMs = delayMs, Beat = 4, Split = split };
                block.Rows.Capacity = endRow - startRow;
                for (int r = startRow; r < endRow; r++)
                    block.Rows.Add(RowText(r));
                return block;
            }
        }

        /// <summary>박 순서로 정렬된 노트를 글자판에 놓는다. 롱노트는 키음 이름(홀드 시작/끝)으로 짝을 짓는다.</summary>
        /// <returns>끝이 없어 단타로 남긴 롱노트 시작 수, 행 상한 밖이라 뺀 노트 수</returns>
        private static (int OrphanHolds, int Dropped) PlaceNotes(BmsGrid grid, List<BmsNote> notes, List<RowSegment> segments, int split)
        {
            var openRow = new int[grid.Lanes];
            Array.Fill(openRow, -1);
            int orphanHolds = 0, dropped = 0;

            // 짝이 없는 홀드 시작은 예전엔 노트가 통째로 사라졌다 → 단타로 남긴다
            void CloseOrphan(int lane)
            {
                if (openRow[lane] < 0) return;
                grid.Tap(openRow[lane], lane);
                openRow[lane] = -1;
                orphanHolds++;
            }

            foreach (var n in notes)
            {
                double rowD = segments == null ? Math.Round(n.Beat * split) : SegmentRow(segments, n.Beat);
                if (!double.IsFinite(rowD) || rowD < 0 || rowD >= grid.Rows)
                {
                    dropped++;
                    continue;
                }
                int row = (int)rowD;

                if (n.Kind == NoteHoldStart)
                {
                    CloseOrphan(n.Lane); // 끝 없이 다시 시작하면 앞의 시작은 단타
                    openRow[n.Lane] = row;
                }
                else if (n.Kind == NoteHoldEnd && openRow[n.Lane] >= 0)
                {
                    grid.Hold(n.Lane, openRow[n.Lane], row);
                    openRow[n.Lane] = -1;
                }
                else
                {
                    grid.Tap(row, n.Lane);
                }
            }

            for (int lane = 0; lane < grid.Lanes; lane++)
                CloseOrphan(lane);
            return (orphanHolds, dropped);
        }
    }
}
