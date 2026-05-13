using System.Drawing.Imaging;


namespace SandArtCanvasLibrary
{
    public class SandArtCanvas : Control
    {
        public bool DrawDebugObjects;
        private readonly uint[] _colorMap = { 0xFF000000, 0xFFFFD700 };

        private Bitmap _bitmapCanvas;
        private Rectangle _bitmapRect;
        private bool[] _chunks; // Static Quadtree
        private bool[] _nextChunks;
        private const int _chunkSize = 32;
        private int _chunksPerRow;
        private int _chunksPerCol;
        private byte[,] _state;
        private bool _isResetting;

        private PeriodicTimer _timer;
        private bool _isMouseDown;
        private Point _mouseLocation;
        private Random _rnd;

        private int _radius;
        
        public SandArtCanvas()
        {
            DrawDebugObjects = false;
            DoubleBuffered = true;
            BackColor = Color.Black;
            Width = 200;
            Height = 200;

            _state = null!;
            _chunks = null!;
            _nextChunks = null;
            _isResetting = false;
            InitializeState();
            
            _timer = new PeriodicTimer(TimeSpan.FromMilliseconds(33));
            _isMouseDown = false;
            _mouseLocation = new Point(0, 0);
            _rnd = new Random();

            _radius = 10;

            
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!DesignMode)
            {
                StartSimulation();
            }
        }
        protected override void OnHandleDestroyed(EventArgs e)
        {
            base.OnHandleDestroyed(e);
            _timer?.Dispose();
            _bitmapCanvas?.Dispose();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _isResetting = true;
            InitializeState();
            _isResetting = false;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Focus();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _isMouseDown = true;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _isMouseDown = false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mouseLocation = e.Location;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.Clear(BackColor);

            PaintState(e);

            if (DrawDebugObjects)
            {
                PaintChunks(e);
            }
        }

        private void PaintState(PaintEventArgs e)
        {
            BitmapData bitmapData = _bitmapCanvas.LockBits(_bitmapRect, ImageLockMode.WriteOnly, _bitmapCanvas.PixelFormat);
            unsafe
            {
                uint* dataPtr = (uint*)bitmapData.Scan0;
                fixed (byte* statePtr = _state)
                {
                    for (int i = 0; i < Width * Height; i++)
                    {
                        dataPtr[i] = _colorMap[statePtr[i]];
                    }
                }
            }

            _bitmapCanvas.UnlockBits(bitmapData);
            e.Graphics.DrawImage(_bitmapCanvas, 0, 0);

        }

        private void PaintChunks(PaintEventArgs e)
        {
            Pen activePen = new Pen(Color.LightGreen);
            Pen nonactivePen = new Pen(Color.Red);

            for (int i = 0; i < _chunks.Length; i++)
            {
                Point pos = GetChunkPosition(i);
                if (_chunks[i])
                {
                    e.Graphics.DrawRectangle(activePen, pos.X, pos.Y, _chunkSize - 1, _chunkSize - 1);
                }
                else
                {
                    e.Graphics.DrawRectangle(nonactivePen, pos.X, pos.Y, _chunkSize - 1, _chunkSize - 1);
                }
            }

            nonactivePen.Dispose();
            activePen.Dispose();
        }

        async private void StartSimulation()
        {
            while (await _timer.WaitForNextTickAsync())
            {
                if (_isResetting)
                {
                    continue;
                }
                if (_isMouseDown && ClientRectangle.Contains(_mouseLocation))
                {
                    PlaceSand();
                }
                UpdateState();

                Invalidate();
                Update();
            }
        }

        private void PlaceSand()
        {
            if (_radius == 0)
            {
                _state[_mouseLocation.Y, _mouseLocation.X] = 1;
                int chunkIdx = GetChunkIdx(_mouseLocation);
                _chunks[chunkIdx] = true;
                return;
            }

            for (int dy = -_radius; dy <= _radius; dy++)
            {
                for (int dx = -_radius; dx <= _radius; dx++)
                {
                    int x = _mouseLocation.X + dx;
                    int y = _mouseLocation.Y + dy;
                    if (ClientRectangle.Contains(x, y) && _rnd.Next(100) > 70 && ((dx * dx) + (dy * dy) <= _radius * _radius))
                    {
                        _state[y, x] = 1;
                        int chunkIdx = GetChunkIdx(x, y);
                        _chunks[chunkIdx] = true;
                    }
                }
            }
        }

        private void UpdateState()
        {
            for (int i = _chunks.Length - 1; i >= 0; i--)
            {
                if (_chunks[i])
                {
                    UpdateChunk(i);
                }
            }
            (_nextChunks, _chunks) = (_chunks, _nextChunks);
            Array.Fill(_nextChunks, false);
        }

        private void UpdateChunk(int chunkIdx)
        {
            _chunks[chunkIdx] = false;
            Point pos = GetChunkPosition(chunkIdx);
            int x = pos.X;
            int y = pos.Y;
            bool topDirty = false;
            bool rightDirty = false;
            bool bottomDirty = false;
            bool leftDirty = false;

            for (int dy = _chunkSize - 1; dy >= 0; dy--)
            {
                int offset = _rnd.Next(_chunkSize);
                for (int i = 0; i < _chunkSize; i++)
                {
                    int dx = (i + offset) % _chunkSize;
                    if (y + dy >= Height - 1 || x + dx >= Width || _state[y + dy, x + dx] == 0)
                    {
                        continue;
                    }
                    

                    if (MoveSand(x + dx, y + dy)) {
                        _nextChunks[chunkIdx] = true;
                        topDirty = topDirty || (y + dy) % _chunkSize == 0;
                        bottomDirty = bottomDirty || (y + dy) % _chunkSize == _chunkSize - 1;

                        leftDirty = leftDirty || (x + dx) % _chunkSize == 0;
                        rightDirty = rightDirty || (x + dx) % _chunkSize == _chunkSize - 1;
                    }
              
                }

            }

            if (topDirty && chunkIdx >= _chunksPerRow)
            {
                _nextChunks[chunkIdx - _chunksPerRow] = true;
            }
            if (bottomDirty && _nextChunks.Length - chunkIdx > _chunksPerRow)
            {
                 _nextChunks[chunkIdx + _chunksPerRow] = true;
            }
            if (leftDirty && chunkIdx % _chunksPerRow != 0)
            {
                 _nextChunks[chunkIdx - 1] = true;
            }
            if (rightDirty && (chunkIdx + 1) % _chunksPerRow != 0)
            {
                 _nextChunks[chunkIdx + 1] = true;
            }

            
        }

        private bool MoveSand(int x, int y)
        {

            if (ValidMove(x, y + 1))
            {
                if(_rnd.Next(20) > 0)
                {
                    _state[y + 1, x] = _state[y, x];
                    _state[y, x] = 0;
                }
                return true;
                
            }

            int choice = RandomMove(x - 1, y + 1, x + 1, y + 1);
            if (choice == 1 && ValidMove(x - 1, y))
            {
                _state[y + 1, x - 1] = _state[y, x];
                _state[y, x] = 0;
                return true;
            }
            else if (choice == 2 && ValidMove(x + 1, y))
            {
                _state[y + 1, x + 1] = _state[y, x];
                _state[y, x] = 0;
                return true;
            }
            return false;
        }

        // Given two moves, chooses 1 randomly if both valid.
        // If one is not valid, the other is choosen instead
        // If none is valid, no move is choosen
        private int RandomMove(int x1, int y1, int x2, int y2)
        {
            if (ValidMove(x1, y1) && ValidMove(x2, y2))
            {
                return _rnd.Next(2) + 1;
            }
            else if (ValidMove(x1, y1))
            {
                return 1;
            } 
            else if (ValidMove(x2, y2))
            {
                return 2;
            }
            return 0;

        }

        private bool ValidMove(int x, int y)
        {
            if (x < 0 || y < 0 || x == Width || y == Height)
            {
                return false;
            }
            if (_state[y, x] == 1)
            {
                return false;
            }
            return true;
        }

        private void InitializeState()
        {
            int width = Math.Max(1, Width);
            int height = Math.Max(1, Height);
            _bitmapCanvas?.Dispose();
            _bitmapCanvas = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            _bitmapRect = new Rectangle(0, 0, width, height);
            _state = new byte[height, width];
            _chunksPerRow = (Width + (_chunkSize - 1)) / _chunkSize;
            _chunksPerCol = (Height + (_chunkSize - 1)) / _chunkSize;
            _chunks = new bool[_chunksPerRow * _chunksPerCol];
            _nextChunks = new bool[_chunksPerRow * _chunksPerCol];
            Array.Fill(_chunks, false);
        }

        private Point GetChunkPosition(int chunkIdx)
        {
            int y = ((int)(chunkIdx / _chunksPerRow)) * _chunkSize;
            int x = (chunkIdx % _chunksPerRow) * _chunkSize;
            return new Point(x, y);
        }

        private int GetChunkIdx(Point pos)
        {
            return GetChunkIdx(pos.X, pos.Y);
        }

        private int GetChunkIdx(int x, int y)
        {
            int r = y / _chunkSize;
            int c = x / _chunkSize;
            return (r * _chunksPerRow) + c;
        }
    }
}
