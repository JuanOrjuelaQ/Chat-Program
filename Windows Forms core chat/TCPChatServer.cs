using System;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;
using System.Linq;

//https://github.com/AbleOpus/NetworkingSamples/blob/master/MultiServer/Program.cs
namespace Windows_Forms_Chat
{
    public class TCPChatServer : TCPChatBase
    {
        
        public Socket serverSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        //connected clients
        public List<ClientSocket> clientSockets = new List<ClientSocket>();

        public static TCPChatServer createInstance(int port, TextBox chatTextBox)
        {
            TCPChatServer tcp = null;
            //setup if port within range and valid chat box given
            if (port > 0 && port < 65535 && chatTextBox != null)
            {
                tcp = new TCPChatServer();
                tcp.port = port;
                tcp.chatTextBox = chatTextBox;

            }

            //return empty if user not enter useful details
            return tcp;
        }

        public void SetupServer()
        {
            chatTextBox.Text += "Setting up server...\n";
            serverSocket.Bind(new IPEndPoint(IPAddress.Any, port));
            serverSocket.Listen(0);
            //kick off thread to read connecting clients, when one connects, it'll call out AcceptCallback function
            serverSocket.BeginAccept(AcceptCallback, this);
            chatTextBox.Text += "Server setup complete\n";
        }



        public void CloseAllSockets()
        {
            foreach (ClientSocket clientSocket in clientSockets)
            {
                clientSocket.socket.Shutdown(SocketShutdown.Both);
                clientSocket.socket.Close();
            }
            clientSockets.Clear();
            serverSocket.Close();
        }

        public void AcceptCallback(IAsyncResult AR)
        {
            Socket joiningSocket;

            try
            {
                joiningSocket = serverSocket.EndAccept(AR);
            }
            catch (ObjectDisposedException) // I cannot seem to avoid this (on exit when properly closing sockets)
            {
                return;
            }

            ClientSocket newClientSocket = new ClientSocket();
            newClientSocket.socket = joiningSocket;

            clientSockets.Add(newClientSocket);
            //start a thread to listen out for this new joining socket. Therefore there is a thread open for each client
            joiningSocket.BeginReceive(newClientSocket.buffer, 0, ClientSocket.BUFFER_SIZE, SocketFlags.None, ReceiveCallback, newClientSocket);
            AddToChat("Client connected, waiting for request...");

            //we finished this accept thread, better kick off another so more people can join
            serverSocket.BeginAccept(AcceptCallback, null);
        }

        public void ReceiveCallback(IAsyncResult AR)
        {
            ClientSocket currentClientSocket = (ClientSocket)AR.AsyncState;
            
            int received;

            try
            {
                received = currentClientSocket.socket.EndReceive(AR);
            }
            catch (SocketException)
            {
                AddToChat("Client forcefully disconnected");
                // Don't shutdown because the socket may be disposed and its disconnected anyway.
                currentClientSocket.socket.Close();
                clientSockets.Remove(currentClientSocket);
                return;
            }

            byte[] recBuf = new byte[received];
            Array.Copy(currentClientSocket.buffer, recBuf, received);
            string text = Encoding.ASCII.GetString(recBuf);

           AddToChat( text );

            if (text.ToLower() == "!commands") // Client requested time
            {
                byte[] data = Encoding.ASCII.GetBytes("Commands are !commands - !about - !who - !whisper - !exit - !time");
                currentClientSocket.socket.Send(data);
                AddToChat("Commands sent to client");
            }
            else if (text.ToLower() == "!who")//Command

            {
                foreach (ClientSocket c in clientSockets)
                {
                    byte[] data = Encoding.ASCII.GetBytes($" username online : {c.username}");
                    currentClientSocket.socket.Send(data);
                }
            }
            else if (text.ToLower() == "!about")
            {
                byte[] data = Encoding.ASCII.GetBytes(" Hello this is a Extension of a networking project to learn the fundamental concepts of netorking architecture also implement server client communication techniques-Date-19-04-2022-Juan Diego Orjuela");
                currentClientSocket.socket.Send(data);
            }
            else if (text.ToLower().Contains("!whisper"))
            {
                string username = text.Split(' ')?[1];// cambiar en todo lado con ?[]
                int startOfMessage = text.IndexOf(username);
                string message = text.Substring(startOfMessage + username.Length);
                ClientSocket targetClient = clientSockets.FirstOrDefault(c => c.username == username);
                if (targetClient != null)
                {
                    byte[] data = Encoding.ASCII.GetBytes($"[{currentClientSocket.username}]" + message);
                    targetClient.socket.Send(data);

                }
                else
                {
                    byte[] data = Encoding.ASCII.GetBytes(" Username was not found ");
                    currentClientSocket.socket.Send(data);
                }


            }
            else if (text.ToLower().Contains("!time"))
            {
                byte[] data = Encoding.ASCII.GetBytes($"({DateTime.Now})");
                currentClientSocket.socket.Send(data);
            }
            else if (text.ToLower().Contains("!username")) // Client wants to set up username
            {
                string newUsername = text.Split(' ')?[1];
                if (clientSockets.Exists(x => x.username == newUsername))
                {
                    //Exists
                    byte[] data = Encoding.ASCII.GetBytes("Username already taken log in failed!");
                    currentClientSocket.socket.Send(data);
                    AddToChat("Username already taken, fail message sent. Disconnecting client.");
                    currentClientSocket.socket.Shutdown(SocketShutdown.Both);
                    currentClientSocket.socket.Close();
                    clientSockets.Remove(currentClientSocket);
                    return;
                }
                else
                {
                    currentClientSocket.username = newUsername;
                    byte[] data = Encoding.ASCII.GetBytes($"Your username is : {currentClientSocket.username}");
                    currentClientSocket.socket.Send(data);
                }
            }
            else if (text.ToLower().Contains("!user")) // Client wants to change username
            {
                string newUsername = text.Split(' ')?[1];
                if (clientSockets.Exists(x => x.username == newUsername))
                {
                    //Exists
                    byte[] data = Encoding.ASCII.GetBytes("Username already taken! Try another one!");
                    currentClientSocket.socket.Send(data);

                }
                else
                {
                    SendToAll($"{currentClientSocket.username} Old username has changed to => {newUsername}", currentClientSocket);
                    currentClientSocket.username = newUsername;
                    byte[] data = Encoding.ASCII.GetBytes($"Your new username is : {currentClientSocket.username}");
                    currentClientSocket.socket.Send(data);

                }
            }
            else if (text.ToLower() == "!exit") // Client wants to exit gracefully
            {
                // Always Shutdown before closing
                currentClientSocket.socket.Shutdown(SocketShutdown.Both);
                currentClientSocket.socket.Close();
                clientSockets.Remove(currentClientSocket);
                AddToChat("Client disconnected");
                return;
            }
            else if (text.ToLower().Contains("!kick"))// Client "moderator" wants to kick somebody from the chat  
            {
                if (currentClientSocket.moderator == true)
                {
                    string usernametokick = text.Split(' ')?[1];
                    ClientSocket client = clientSockets.FirstOrDefault(c => c.username == usernametokick);
                    if (client == null)

                    {
                        AddToChat("Client not found ");
                    }
                    else
                    {
                        //code for kicking out user
                        client.socket.Shutdown(SocketShutdown.Both);
                        client.socket.Disconnect(false);
                        clientSockets.Remove(client);
                        AddToChat("Client kicked out ");
                    }
                }
                else
                {
                    byte[] data = Encoding.ASCII.GetBytes($"You are not a Moderator :");
                    currentClientSocket.socket.Send(data);
                }
            }
            else
            {
                //normal message broadcast out to all clients

                SendToAll(text, currentClientSocket);

            }



            //we just received a message from this socket, better keep an ear out with another thread for the next one
            currentClientSocket.socket.BeginReceive(currentClientSocket.buffer, 0, ClientSocket.BUFFER_SIZE, SocketFlags.None, ReceiveCallback, currentClientSocket);
        }

        public void SendToAll(string str, ClientSocket from)
        {
            if (from == null) //Make sure server is sending message 
            {
                if (str.ToLower().Contains("!mod "))
                {
                    string username = str.Split(' ')[1].Trim();
                    ClientSocket client = clientSockets.FirstOrDefault(c => c.username == username);
                    if (client == null)
                    {
                        AddToChat("Client not found ");

                        return;
                    }
                    bool isModerator = client.moderator;

                    if (isModerator == true)
                    {
                        AddToChat("Client will be deleted from Moderator list!");
                    }
                    else
                    {
                        AddToChat("Client will be added to Moderator list!");
                    }
                    client.moderator = !isModerator;

                }

                else if (str.ToLower() == "!mods")
                {

                    ClientSocket[] clients = clientSockets.Where(c => c.moderator == true).ToArray();
                    if (clients.Length == 0)
                    {
                        AddToChat("There is not Moderators in the room!");
                        return;
                    }

                    AddToChat(" Moderators in this room are:");
                    foreach (ClientSocket c in clients)

                    {
                        AddToChat($"- {c.username}");
                    }
                    return;
                }
            }


            foreach(ClientSocket c in clientSockets)
            {
                if(from == null || !from.socket.Equals(c))
                {
                    byte[] data = Encoding.ASCII.GetBytes($"[{from?.username}]:{str}");
                    c.socket.Send(data);
                }

            }
        }

        
    }
}
