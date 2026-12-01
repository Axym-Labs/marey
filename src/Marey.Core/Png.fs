namespace Marey

open System

// ======================================================================================
// PNG ENCODING, BY HAND
//
// The `Raster` node has to become bytes: `<image href="data:image/png;base64,...">` in SVG,
// and a sidecar `.png` beside a `.tex` for TikZ's `\includegraphics`. Neither path may take a
// dependency: Core takes none, and the SVG backend's selling point is that it is pure F#, works
// under Fable and works in notebooks.
//
// So the encoder is written out, DEFLATE included, in integer arithmetic that .NET and Fable
// agree on to the byte: the SVG goldens embed these PNGs and are compared under both. It is
// short because it is simple. One block of DEFLATE's *fixed* Huffman codes (no code tables to
// build or send), greedy LZ77 over the 32 KiB window with a bounded hash chain, and each row
// given the PNG filter whose bytes are smallest in absolute sum, the heuristic libpng uses. A
// heatmap or a rasterised layer comes out a fraction of its pixels; dynamic Huffman codes would
// take a further fifth or so, at the cost of a code-length encoder, and are not here.
//
// It stored its blocks uncompressed until rasterised layers (a figure's dense layer drawn as an
// image in its SVG) made raster output a size-sensitive path: one such SVG was 8.9 MB.
//
// It lives here rather than in the SVG backend, where it was first written on the reasoning that
// the Skia backend writes PNGs through libpng anyway. That reasoning holds for Skia and fails for
// TikZ's sidecar, which must not acquire a native dependency to write a `.png` next to a `.tex`.
// Second consumer, so the promote-on-the-second-consumer rule applies.
//
// The promotion breaks nothing and needed no alias, because `Png` was a *sibling* of `Svg` in
// `namespace Marey` rather than nested inside it. Its fully-qualified name was `Marey.Png`
// before the move and is `Marey.Png` after it; the SVG backend's `Png.dataUri` call resolves to
// this file with no edit, and so does any caller downstream.
// ======================================================================================

/// A minimal, dependency-free PNG encoder for RGBA8 images.
[<RequireQualifiedAccess>]
module internal Png =

    let private crcTable =
        let t = Array.zeroCreate<uint32> 256

        for n in 0..255 do
            let mutable c = uint32 n

            for _ in 0..7 do
                c <- if c &&& 1u <> 0u then 0xEDB88320u ^^^ (c >>> 1) else c >>> 1

            t.[n] <- c

        t

    let private crc32 (data: byte[]) =
        let mutable c = 0xFFFFFFFFu

        for i in 0 .. data.Length - 1 do
            c <- crcTable.[int ((c ^^^ uint32 data.[i]) &&& 0xFFu)] ^^^ (c >>> 8)

        c ^^^ 0xFFFFFFFFu

    /// Adler-32 over the *uncompressed* stream, as zlib requires. The largest prime below
    /// 65 536 is the modulus; taking it every byte is slower than the usual 5552-byte
    /// deferral and is not worth the extra code here.
    let private adler32 (data: byte[]) =
        let mutable a = 1u
        let mutable b = 0u

        for i in 0 .. data.Length - 1 do
            a <- (a + uint32 data.[i]) % 65521u
            b <- (b + a) % 65521u

        (b <<< 16) ||| a

    let private putBE32 (out: ResizeArray<byte>) (v: uint32) =
        out.Add(byte (v >>> 24))
        out.Add(byte (v >>> 16))
        out.Add(byte (v >>> 8))
        out.Add(byte v)

    let private chunk (out: ResizeArray<byte>) (tag: string) (data: byte[]) =
        putBE32 out (uint32 data.Length)
        // The CRC covers the type tag and the payload, but not the length field.
        let tagged = Array.zeroCreate<byte> (4 + data.Length)

        for i in 0..3 do
            tagged.[i] <- byte tag.[i]

        Array.blit data 0 tagged 4 data.Length
        out.AddRange tagged
        putBE32 out (crc32 tagged)

    /// Bits written least significant first, as DEFLATE packs them.
    type private BitWriter(capacity: int) =
        let out = ResizeArray<byte>(capacity)
        let mutable acc = 0
        let mutable count = 0

        /// The low `n` bits of `value`, at most 16.
        member _.Put (value: int) (n: int) =
            acc <- acc ||| (value <<< count)
            count <- count + n

            while count >= 8 do
                out.Add(byte (acc &&& 0xFF))
                acc <- acc >>> 8
                count <- count - 8

        /// A Huffman code, which DEFLATE writes from its most significant bit.
        member this.Code (code: int) (n: int) =
            let mutable reversed = 0

            for i in 0 .. n - 1 do
                reversed <- (reversed <<< 1) ||| ((code >>> i) &&& 1)

            this.Put reversed n

        member _.Flush() =
            if count > 0 then
                out.Add(byte (acc &&& 0xFF))
                acc <- 0
                count <- 0

        member _.Out = out

    /// The fixed literal/length code of a symbol 0–287, as RFC 1951 fixes them.
    let private literal (bits: BitWriter) (symbol: int) =
        if symbol < 144 then bits.Code (0x30 + symbol) 8
        elif symbol < 256 then bits.Code (0x190 + symbol - 144) 9
        elif symbol < 280 then bits.Code (symbol - 256) 7
        else bits.Code (0xC0 + symbol - 280) 8

    let private lengthBase =
        [| 3; 4; 5; 6; 7; 8; 9; 10; 11; 13; 15; 17; 19; 23; 27; 31; 35; 43; 51; 59; 67; 83; 99; 115; 131; 163; 195; 227; 258 |]

    let private lengthExtra =
        [| 0; 0; 0; 0; 0; 0; 0; 0; 1; 1; 1; 1; 2; 2; 2; 2; 3; 3; 3; 3; 4; 4; 4; 4; 5; 5; 5; 5; 0 |]

    let private distanceBase =
        [| 1; 2; 3; 4; 5; 7; 9; 13; 17; 25; 33; 49; 65; 97; 129; 193; 257; 385; 513; 769; 1025; 1537
           2049; 3073; 4097; 6145; 8193; 12289; 16385; 24577 |]

    let private distanceExtra =
        [| 0; 0; 0; 0; 1; 1; 2; 2; 3; 3; 4; 4; 5; 5; 6; 6; 7; 7; 8; 8; 9; 9; 10; 10; 11; 11; 12; 12; 13; 13 |]

    /// The last index whose base is at most `v`.
    let private codeOf (bases: int[]) (v: int) =
        let mutable i = bases.Length - 1

        while bases.[i] > v do
            i <- i - 1

        i

    [<Literal>]
    let private Window = 32768

    [<Literal>]
    let private MinMatch = 3

    [<Literal>]
    let private MaxMatch = 258

    /// How many earlier positions with the same three bytes a match is sought among. A bound
    /// keeps a long run of one colour linear; 32 is zlib's default level's order.
    [<Literal>]
    let private MaxChain = 32

    /// One final block of fixed Huffman codes over greedy LZ77 matches.
    let private deflate (data: byte[]) : byte[] =
        let n = data.Length
        let bits = BitWriter(n / 4 + 64)
        bits.Put 1 1 // BFINAL
        bits.Put 1 2 // BTYPE = 01, fixed Huffman codes

        let head = Array.create Window -1
        let prev = Array.create Window -1

        let hashAt (i: int) =
            ((int data.[i] <<< 10) ^^^ (int data.[i + 1] <<< 5) ^^^ int data.[i + 2]) &&& (Window - 1)

        let insert (i: int) =
            if i + MinMatch <= n then
                let h = hashAt i
                prev.[i &&& (Window - 1)] <- head.[h]
                head.[h] <- i

        let mutable i = 0

        while i < n do
            let mutable bestLength = 0
            let mutable bestDistance = 0

            if i + MinMatch <= n then
                let limit = min MaxMatch (n - i)
                let mutable candidate = head.[hashAt i]
                let mutable chain = 0

                while candidate >= 0 && i - candidate <= Window && chain < MaxChain && bestLength < limit do
                    let mutable length = 0

                    while length < limit && data.[candidate + length] = data.[i + length] do
                        length <- length + 1

                    if length > bestLength then
                        bestLength <- length
                        bestDistance <- i - candidate

                    let next = prev.[candidate &&& (Window - 1)]
                    // An entry older than the window, or overwritten by a newer position, ends it.
                    candidate <- if next < candidate then next else -1
                    chain <- chain + 1

            if bestLength >= MinMatch then
                let lc = codeOf lengthBase bestLength
                literal bits (257 + lc)
                bits.Put (bestLength - lengthBase.[lc]) lengthExtra.[lc]
                let dc = codeOf distanceBase bestDistance
                bits.Code dc 5
                bits.Put (bestDistance - distanceBase.[dc]) distanceExtra.[dc]

                for k in i .. i + bestLength - 1 do
                    insert k

                i <- i + bestLength
            else
                literal bits (int data.[i])
                insert i
                i <- i + 1

        literal bits 256 // end of block
        bits.Flush()
        bits.Out.ToArray()

    /// The zlib container: a two-byte header, the DEFLATE stream, Adler-32 of what it holds.
    let private zlib (raw: byte[]) =
        let out = ResizeArray<byte>(raw.Length / 4 + 64)
        // CMF = 0x78: deflate, 32 KiB window. FLG = 0x01 makes 0x7801 divisible by 31, which
        // is what the header check requires, with FLEVEL = 0 and no preset dictionary.
        out.Add 0x78uy
        out.Add 0x01uy
        out.AddRange(deflate raw)
        putBE32 out (adler32 raw)
        out.ToArray()

    /// Paeth's predictor: whichever of left, above and upper left is nearest left + above − upper left.
    let private paeth (a: int) (b: int) (c: int) =
        let p = a + b - c
        let pa = abs (p - a)
        let pb = abs (p - b)
        let pc = abs (p - c)
        if pa <= pb && pa <= pc then a elif pb <= pc then b else c

    /// Encode raw RGBA8 pixels, row-major with the top row first, as a PNG byte stream.
    ///
    /// A short pixel array is padded with transparent black rather than throwing: a backend
    /// that crashes the whole render because one heatmap was built wrong is worse than one
    /// that draws the heatmap wrong. The caller is expected to have checked.
    let encode (width: int) (height: int) (rgba: byte[]) : byte[] =
        let w = max 1 width
        let h = max 1 height
        let src = if isNull rgba then Array.empty else rgba
        let stride = w * 4
        let pixels = Array.zeroCreate<byte> (stride * h)
        Array.blit src 0 pixels 0 (min src.Length pixels.Length)

        // Each row behind its filter-type byte, filtered by the type whose output has the
        // smallest sum of absolute values (as signed bytes): the rows that compress best.
        let raw = Array.zeroCreate<byte> ((stride + 1) * h)
        let candidate = Array.init 5 (fun _ -> Array.zeroCreate<byte> stride)

        for y in 0 .. h - 1 do
            let row = y * stride
            let up = row - stride

            for x in 0 .. stride - 1 do
                let v = int pixels.[row + x]
                let a = if x >= 4 then int pixels.[row + x - 4] else 0
                let b = if y > 0 then int pixels.[up + x] else 0
                let c = if x >= 4 && y > 0 then int pixels.[up + x - 4] else 0
                candidate.[0].[x] <- byte v
                candidate.[1].[x] <- byte ((v - a) &&& 0xFF)
                candidate.[2].[x] <- byte ((v - b) &&& 0xFF)
                candidate.[3].[x] <- byte ((v - (a + b) / 2) &&& 0xFF)
                candidate.[4].[x] <- byte ((v - paeth a b c) &&& 0xFF)

            let cost (f: byte[]) =
                let mutable sum = 0

                for x in 0 .. stride - 1 do
                    let v = int f.[x]
                    sum <- sum + (if v < 128 then v else 256 - v)

                sum

            let mutable best = 0
            let mutable bestCost = cost candidate.[0]

            for f in 1..4 do
                let c = cost candidate.[f]

                if c < bestCost then
                    best <- f
                    bestCost <- c

            raw.[y * (stride + 1)] <- byte best
            Array.blit candidate.[best] 0 raw (y * (stride + 1) + 1) stride

        let out = ResizeArray<byte>(raw.Length / 4 + 256)
        out.AddRange [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |]

        let ihdr =
            [| byte (w >>> 24)
               byte (w >>> 16)
               byte (w >>> 8)
               byte w
               byte (h >>> 24)
               byte (h >>> 16)
               byte (h >>> 8)
               byte h
               8uy // bit depth
               6uy // colour type 6 = truecolour with alpha
               0uy // compression method: deflate
               0uy // filter method: adaptive, the only one defined
               0uy |] // interlace: none

        chunk out "IHDR" ihdr
        chunk out "IDAT" (zlib raw)
        chunk out "IEND" Array.empty
        out.ToArray()

    /// Encode an image as a `data:` URI ready to drop into an href attribute.
    let dataUri (img: Image) : string =
        "data:image/png;base64," + Convert.ToBase64String(encode img.Width img.Height img.Rgba)
