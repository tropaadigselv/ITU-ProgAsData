(* File Cont/Icon.fs 

   Abstract syntax and interpreter for micro-Icon, a language where an 
   expression can produce more than one result.  

   sestoft@itu.dk * 2010-05-18

   ---

   For a description of micro-Icon, see Chapter 11: Continuations, in
   Programming Language Concepts for Software Developers.

   As described there, the interpreter (eval e cont econt) has two
   continuations:

      * a success continuation cont, that is called on the result v of
        the expression e, in case it has one;

      * a failure continuation econt, that is called on () in case the
        expression e has no result.
 *)

module Icon

open System

(* Micro-Icon abstract syntax *)

type expr = 
  | CstI of int
  | CstS of string
  | FromTo of int * int
  | Write of expr
  | If of expr * expr * expr
  | Prim of string * expr * expr 
  | Prim1 of string * expr // Code added
  | And of expr * expr
  | Or  of expr * expr
  | Seq of expr * expr
  | Every of expr 
  | FnGen of (unit -> int option) // Exam set Jan 2026
  | FnGenN of int * (unit -> int option) // Exam set Jan 2026
  | RandomFromList of int * int list // Exam set Jan 2024
  | Fail;;

(* Runtime values and runtime continuations *)

type value = 
  | Int of int
  | Str of string;;

type econt = unit -> value;;

type cont = value -> econt -> value;;

(* Print to console *)

let write v =
    match v with 
    | Int i -> printf "%d " i
    | Str s -> printf "%s " s;;

(* Expression evaluation with backtracking *)

let rec eval (e : expr) (cont : cont) (econt : econt) = 
    match e with
    | CstI i -> cont (Int i) econt
    | CstS s  -> cont (Str s) econt
    | FromTo(i1, i2) -> 
      let rec loop i = 
          if i <= i2 then 
              cont (Int i) (fun () -> loop (i+1))
          else 
              econt ()
      loop i1
    | Write e -> 
      eval e (fun v -> fun econt1 -> (write v; cont v econt1)) econt
    | If(e1, e2, e3) -> 
      eval e1 (fun _ -> fun _ -> eval e2 cont econt)
              (fun () -> eval e3 cont econt)
    | Prim(ope, e1, e2) -> 
      eval e1 (fun v1 -> fun econt1 ->
          eval e2 (fun v2 -> fun econt2 -> 
              match (ope, v1, v2) with
              | ("+", Int i1, Int i2) -> 
                  cont (Int(i1+i2)) econt2 
              | ("*", Int i1, Int i2) -> 
                  cont (Int(i1*i2)) econt2
              | ("<", Int i1, Int i2) -> 
                  if i1<i2 then 
                      cont (Int i2) econt2
                  else
                      econt2 ()
              | _ -> Str "unknown prim2")
              econt1)
          econt
    | Prim1 (ope, e) ->
      eval e (fun v -> fun econt1 ->
        match (ope, v) with 
        | ("sqr", Int i) ->
            cont (Int (i * i)) econt1
        | ("even", Int i) ->
            if i % 2 = 0 then
                cont (Int i) econt1
            else    
                econt1 ()
        | ("multiples", Int i) ->
            let rec loop v = 
                cont (Int v) (fun () -> loop (i+v))
            loop i
        | _ -> Str "unknown prim1") 
       econt
    | And(e1, e2) -> 
      eval e1 (fun _ -> fun econt1 -> eval e2 cont econt1) econt
    | Or(e1, e2) -> 
      eval e1 cont (fun () -> eval e2 cont econt)
    | Seq(e1, e2) -> 
      eval e1 (fun _ -> fun econt1 -> eval e2 cont econt)
              (fun () -> eval e2 cont econt)
    | Every e -> 
      eval e (fun _ -> fun econt1 -> econt1 ())
             (fun () -> cont (Int 0) econt)
    | FnGen f ->
      let rec aux () =
        match f () with
        | Some v -> cont (Int v) (fun () -> aux ())
        | None -> econt ()
      aux ()
    | FnGenN (N, f) ->
      let rec aux i =
        if i < N then
          match f () with
          | Some v -> cont (Int v) (fun () -> aux (i+1))
          | None -> econt ()
        else
          econt ()
      aux 0
    | RandomFromList (N, xs) ->
      let r = Random()
      let rec aux i = 
        if i < N then
          let num = xs[r.Next(xs.Length)]
          cont (Int num) (fun () -> aux (i+1))
        else
          econt ()
      aux 0
    | Fail -> econt ()

let run e = eval e (fun v -> fun _ -> v) (fun () -> (printfn "Failed"; Int 0));


(* Examples in abstract syntax *)

// (write(1 to 3)) ; fail
let ex1 = Seq(Write (FromTo(1, 3)), Fail);

// (write(1 to 3)) & fail
let ex2 = And(Write (FromTo(1, 3)), Fail);

// (write((1 to 3) & (4 to 6))) & fail
let ex3and = And(Write(And(FromTo(1, 3), FromTo(4, 6))), Fail);

// (write((1 to 3) | (4 to 6))) & fail
let ex3or  = And(Write(Or(FromTo(1, 3), FromTo(4, 6))), Fail);

// (write((1 to 3) ; (4 to 6))) & fail
let ex3seq = And(Write(Seq(FromTo(1, 3), FromTo(4, 6))), Fail);

// write((1 to 3) & ((4 to 6) & "found"))
let ex4 = Write(And(FromTo(1, 3), And(FromTo(4, 6), CstS "found")));

// every(write(1 to 3))
let ex5 = Every (Write (FromTo(1, 3)));

// (every(write(1 to 3)) & (4 to 6))
let ex6 = And(Every (Write (FromTo(1, 3))), FromTo(4, 6));

// every(write((1 to 3) + (4 to 6)))
let ex7 = Every(Write(Prim("+", FromTo(1,3), FromTo(4, 6))));

// write(4 < (1 to 10))
let ex8 = Write(Prim("<", CstI 4, FromTo(1, 10)));

// every(write(4 < (1 to 10)))
let ex9 = Every(Write(Prim("<", CstI 4, FromTo(1, 10))));

let ex10 = Every(Write(Prim("+", CstI 1, Prim("*", CstI 2, FromTo(1,4)))));
// 3 5 7 9

let ex11 = Every(Write(Prim("+", Prim("*", CstI 10, FromTo(2,4)), FromTo(1,2))));
// 21 22 31 32 41 42

let ex12 = Write(Prim ("<", CstI 50, Prim("*", CstI 7, FromTo(1, 10))));
// 56

let ex13 = Write(Prim1("sqr", CstI 2));
// 4

let ex14 = Every(Write(Prim1("even", FromTo(1,10))));
// 2 4 6 8 10

let ex15 = Every(Write(Prim1("multiples", CstI 3)));
// DONT

let ex16 = Write(Prim("<", CstI 50, Prim1("multiples", CstI 7)));
// 56

// === OLD EXAM JAN2026 ===

let iconQ1 = Every(Write(Prim("+", CstI 3, Prim("<", CstI 6, FromTo(5, 9)))));
// 10 11 12

let f5Gen() =
  let mutable i = 0
  fun () -> if i < 5 then i <- i+1; Some (i-1)
                     else None

let iconQ2 = Every(Write(FnGen (f5Gen())))

let fibGen() =
  let mutable f0 = 0
  let mutable f1 = 1
  fun () ->
    let next = f0 + f1
    f0 <- f1
    f1 <- next
    Some next

let iconQ5 = Every(Write(FnGenN (10,fibGen())))

let iconQ6 = Every(Write(FnGen (fibGen())))

// === OLD EXAM JAN2024 ===

let icon24q1 = Every(Write(FromTo(5, 12)))

let icon24q2 = Every(Write(Prim("*", FromTo(1, 20), CstI 3)))

let icon24q3 = Every(Write(Prim("+", CstI 1, Prim("*", FromTo(1, 20), CstI 3))))

let icon24q4 = Every(Write(RandomFromList(3, [1;2;3;4;5])))

// N = 0
let icon24q5_0 = Every(Write(RandomFromList(0,[1;2;3;4;5])))

// Generer flere tal end elementer i listen
let icon24q5_1 = Every(Write(RandomFromList(10,[1;2;3;4;5])))

// Kun et element i listen
let icon24q5_2 = Every(Write(RandomFromList(3,[1])))

// Tom liste
let icon24q5_3 = Every(Write(RandomFromList(3,[])))

// xs.Length = N
let icon24q5_4 = Every(Write(RandomFromList(5,[1;2;3;4;5])))

// Negativ N
let icon24q5_5 = Every(Write(RandomFromList(-3,[1;2;3;4;5])))

// Negative elementer i listen
let icon24q5_6 = Every(Write(RandomFromList(5,[-1;0;-3;4;-5])))

// Liste med flere af samme værdi
let icon24q5_7 = Every(Write(RandomFromList(5,[42;42;42])))
