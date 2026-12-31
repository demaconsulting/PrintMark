namespace DemaConsulting.PrintMark;

/// <summary>
///     Carries the cancellation token and the progress sink of one compilation through the stages of the pipeline.
/// </summary>
/// <remarks>
///     <para>
///         One instance serves one compilation and holds no other state, so compilations of one loaded project that run at the
///         same time stay independent. The stages call <see cref="Check()"/> at their boundaries (a part, a page, a block, a
///         file, a picture) and <see cref="Advance"/> where a progress report is due.
///     </para>
///     <para>
///         <see cref="Advance"/> checks the token, reports, and checks again. The first check stops the work that has not
///         started; the second makes a callback that cancels from inside its report take effect at once, so that no further
///         unit of work starts after the report that cancelled.
///     </para>
///     <para>
///         The progress contract: <see cref="Advance"/> calls <see cref="IProgress{T}.Report(T)"/> synchronously on the
///         compiling thread, at the boundary that the report describes, and checks the token right after the call returns.
///         A sink that runs the handler on the compiling thread (a class that implements <see cref="IProgress{T}"/>
///         directly) therefore stops the compilation at exactly that boundary. A <see cref="Progress{T}"/> captures the
///         <see cref="SynchronizationContext"/> and posts its handler, so the handler runs later: a cancellation that it
///         makes is cooperative and is seen at a later boundary, and one that arrives after the
///         <see cref="CompilePhase.Writing"/> report can be too late to stop the write. Cancellation is cooperative through
///         the token in every case.
///     </para>
/// </remarks>
/// <param name="Token">The token that cancels the compilation.</param>
/// <param name="Progress">The sink of the progress reports, or <see langword="null"/> for none.</param>
internal sealed record CompileControl(CancellationToken Token, IProgress<CompileProgress>? Progress)
{
    /// <summary>
    ///     Gets a control that is never cancelled and reports nothing: what a stage uses when it is run on its own.
    /// </summary>
    public static CompileControl None { get; } = new(CancellationToken.None, null);

    /// <summary>
    ///     Gets the test seam of the named checkpoints, or <see langword="null"/> (the only value of a real compilation).
    /// </summary>
    /// <remarks>
    ///     A checkpoint that has a name (see <see cref="Checkpoints"/>) calls this action with its name immediately before it
    ///     checks the token, so a test can cancel the token exactly when one named checkpoint is reached and prove that this
    ///     checkpoint, and no other check, ends the work. The seam is internal, holds no state, and costs one null check.
    /// </remarks>
    internal Action<string>? Checkpoint { get; init; }

    /// <summary>
    ///     Throws when the compilation has been cancelled.
    /// </summary>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public void Check() => Token.ThrowIfCancellationRequested();

    /// <summary>
    ///     Throws when the compilation has been cancelled, at a checkpoint that has a name for the tests.
    /// </summary>
    /// <param name="checkpoint">The name of the checkpoint, one of <see cref="Checkpoints"/>.</param>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public void Check(string checkpoint) => CheckAt(Token, Checkpoint, checkpoint);

    /// <summary>
    ///     Throws when a token is cancelled, at a checkpoint that has a name for the tests: for the stages that take the token
    ///     and the seam on their own (the parser and the loader).
    /// </summary>
    /// <param name="token">The token.</param>
    /// <param name="checkpoint">The test seam, or <see langword="null"/> for none.</param>
    /// <param name="name">The name of the checkpoint, one of <see cref="Checkpoints"/>.</param>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public static void CheckAt(CancellationToken token, Action<string>? checkpoint, string name)
    {
        checkpoint?.Invoke(name);
        token.ThrowIfCancellationRequested();
    }

    /// <summary>
    ///     Starts a unit of work: checks the token, reports the progress, and checks the token again.
    /// </summary>
    /// <param name="progress">The report.</param>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled before or by the report.</exception>
    public void Advance(CompileProgress progress)
    {
        Token.ThrowIfCancellationRequested();
        Progress?.Report(progress);
        Token.ThrowIfCancellationRequested();
    }

    /// <summary>
    ///     The names of the checkpoints that call the test seam (<see cref="Checkpoint"/>): the checks that no progress report
    ///     precedes or repeats, which a test can only reach by canceling exactly at the check.
    /// </summary>
    internal static class Checkpoints
    {
        /// <summary>
        ///     The check at the entry of the shared pipeline, after the arguments are validated and before anything else runs.
        /// </summary>
        public const string Entry = "compile-entry";

        /// <summary>
        ///     The check of the Markdown parser before it parses each source.
        /// </summary>
        public const string ParseSource = "parse-source";

        /// <summary>
        ///     The check of the project loader before it expands and reads each part.
        /// </summary>
        public const string LoadPart = "load-part";

        /// <summary>
        ///     The check of the project loader before it reads each file of a part.
        /// </summary>
        public const string LoadFile = "load-file";

        /// <summary>
        ///     The check of the renderer after the last page is drawn, before the file is saved.
        /// </summary>
        public const string RenderSave = "render-save";
    }
}
