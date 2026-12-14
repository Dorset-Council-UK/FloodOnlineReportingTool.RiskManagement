declare module "*.css";
declare module "*.scss";
declare module "*.sass";

declare namespace DotNet {
    interface JSStreamReference {
        readonly __jsObjectId: number;
        readonly __jsStreamReferenceLength: number;
    }

    function createJSStreamReference(data: Blob): JSStreamReference;
    function disposeJSObjectReference(reference: JSStreamReference): void;
}