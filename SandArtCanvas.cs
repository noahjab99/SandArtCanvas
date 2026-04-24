using System.Drawing.Imaging;


namespace SandArtCanvasLibrary
{
    public class SandArtCanvas : Control
    {
        public bool DrawDebugObjects;
        private readonly uint[] _colorMap = { 0xFF000000, 0xFFFFD700 };

        private bool[] _chunks; // Static Quadtree
        private const int _chunkSize = 32;
        private int _chunksPerRow;
        private int _chunksPerCol;
        private byte[,] _state;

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

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            InitializeState();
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
                //PaintChunks(e);
            }
        }

        private void PaintState(PaintEventArgs e)
        {
            Bitmap bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            Rectangle rect = new Rectangle(0, 0, Width, Height);
            BitmapData bitmapData = bitmap.LockBits(rect, ImageLockMode.WriteOnly, bitmap.PixelFormat);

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

            bitmap.UnlockBits(bitmapData);
            e.Graphics.DrawImage(bitmap, 0, 0);
            bitmap.Dispose();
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
                    if (ClientRectangle.Contains(x, y) && _rnd.Next(100) > 80 && (Math.Pow(dx, 2) + Math.Pow(dy, 2) <= Math.Pow(_radius, 2)))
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
        }

        private void UpdateChunk(int chunkIdx)
        {
            _chunks[chunkIdx] = false;
            Point pos = GetChunkPosition(chunkIdx);
            int x = pos.X;
            int y = pos.Y;
            
            for (int dy = _chunkSize - 1; dy >= 0; dy--)
            {
                int offset = _rnd.Next(_chunkSize);
                for (int i = 0; i < _chunkSize; i++)
                {
                    int dx = (i + offset) % _chunkSize;
                    if (y + dy >= Height - 1 || _state[y + dy, x + dx] == 0)
                    {
                        continue;
                    }
                    MoveSand(x + dx, y + dy);
                }
            }
        }

        private bool MoveSand(int x, int y)
        {
            bool moved = false;
            int chunkMid = GetChunkIdx(x, y + 1);
            int chunkLeft = GetChunkIdx(x - 1, y + 1);
            int chunkRight = GetChunkIdx(x + 1, y + 1);

            if (_state[y + 1, x] == 0)
            {
                _state[y + 1, x] = _state[y, x];
                _state[y, x] = 0;
                _chunks[chunkMid] = true;
                moved = true;

            }
            else if (x > 0 && x < Width - 1 && _state[y + 1, x + 1] == 0 && _state[y + 1, x - 1] == 0)
            {
                int choice = _rnd.Next(0, 2);
                if (choice == 0)
                {
                    _state[y + 1, x - 1] = _state[y, x];
                    _chunks[chunkLeft] = true;
                }
                else
                {
                    _state[y + 1, x + 1] = _state[y, x];
                    _chunks[chunkRight] = true;
                }
                _state[y, x] = 0;
                moved = true;
            }
            else if (x > 0 && _state[y + 1, x - 1] == 0)
            {
                _state[y + 1, x - 1] = _state[y, x];
                _state[y, x] = 0;
                _chunks[chunkLeft] = true;
                moved = true;
            }
            else if (x < Width - 1 && _state[y + 1, x + 1] == 0)
            {
                _state[y + 1, x + 1] = _state[y, x];
                _state[y, x] = 0;
                _chunks[chunkRight] = true;
                moved = true;
            }
            return moved;
        }

        private void InitializeState()
        {
            _state = new byte[Height, Width];
            _chunksPerRow = (Width + (_chunkSize - 1)) / _chunkSize;
            _chunksPerCol = (Height + (_chunkSize - 1)) / _chunkSize;
            _chunks = new bool[_chunksPerRow * _chunksPerCol];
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
